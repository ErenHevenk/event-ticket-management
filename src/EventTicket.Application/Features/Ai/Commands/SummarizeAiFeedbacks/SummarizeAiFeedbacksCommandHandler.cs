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
    IAiService aiService)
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
            // Trimmed before the comparison: the submit handler already stores a blank
            // comment as null, but a row written by a migration or by hand can still hold
            // nothing but spaces, and there is no reason to spend a slot on it.
            .Where(feedback => feedback.EventId == request.EventId
                               && feedback.Comment != null
                               && feedback.Comment.Trim() != "")
            .OrderByDescending(feedback => feedback.CreatedDate)
            .Take(MaxCommentsSent)
            .Select(feedback => feedback.Comment!)
            .ToListAsync(cancellationToken);

        if (comments.Count == 0)
        {
            return AiAssistResponseDto.From(AiResult.Failure(AiFailureReason.NothingToProcess));
        }

        var result = await aiService.SummarizeFeedbacksAsync(comments, cancellationToken);

        return AiAssistResponseDto.From(result);
    }
}
