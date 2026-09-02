using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Ai.Dtos;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Ai.Commands.SummarizeAiFeedbacks;

public sealed class SummarizeAiFeedbacksCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IAiService aiService,
    IAuditTrail auditTrail)
    : IRequestHandler<SummarizeAiFeedbacksCommand, AiAssistResponseDto>
{
    /// <summary>
    /// How many comments travel to the provider. A ceiling keeps one popular event from
    /// turning a summary request into an unbounded bill, and the newest comments are the
    /// ones an organizer wants summarised anyway.
    /// </summary>
    public const int MaxCommentsSent = 50;

    public async Task<AiAssistResponseDto> Handle(
        SummarizeAiFeedbacksCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);

        if (currentUser.Role is not { } role || !EventRules.CanBeManagedBy(@event, userId, role))
        {
            throw new ForbiddenAccessException("You can only summarise feedback for your own events.");
        }

        var comments = await context.Feedbacks
            .AsNoTracking()
            // Only null and exactly-empty are decided in SQL, because those two mean the
            // same thing in every provider. Whitespace is not asked here on purpose: see
            // below.
            .Where(feedback => feedback.EventId == request.EventId
                               && feedback.Comment != null
                               && feedback.Comment != "")
            .OrderByDescending(feedback => feedback.CreatedDate)
            .Take(MaxCommentsSent)
            .Select(feedback => feedback.Comment!)
            .ToListAsync(cancellationToken);

        // Whitespace is decided in .NET, where the answer does not depend on how a provider
        // chose to translate Trim(). Npgsql renders it as btrim(comment, E' \t\n\r') - four
        // characters - while .NET's Trim() removes every Unicode space, so a comment made of
        // non-breaking spaces survived the SQL guard and reached the provider. The submit
        // handler stores a blank comment as null, but a row written by a migration or by hand
        // does not go through it.
        //
        // This runs after Take, so an event whose newest comments are all blank sends fewer
        // than MaxCommentsSent. That is the right outcome: they are not comments.
        var usable = comments.Where(comment => !string.IsNullOrWhiteSpace(comment)).ToList();

        if (usable.Count == 0)
        {
            return AiAssistResponseDto.From(AiResult.Failure(AiFailureReason.NothingToProcess));
        }

        var result = await aiService.SummarizeFeedbacksAsync(usable, cancellationToken);

        // Only when the provider was reached and misbehaved - see AiAuditActions. The id is
        // the event the summary was asked about, which is what makes the row worth reading.
        if (AiAuditActions.ForOutcome(result.FailureReason) is { } action)
        {
            auditTrail.Record(action, AiAuditActions.EntityName, request.EventId);
        }

        return AiAssistResponseDto.From(result);
    }
}
