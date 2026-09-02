using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Feedback.Dtos;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;
using FeedbackEntity = EventTicket.Domain.Entities.Feedback;

namespace EventTicket.Application.Features.Feedback.Commands.SubmitFeedback;

public sealed class SubmitFeedbackCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    IAuditTrail auditTrail)
    : IRequestHandler<SubmitFeedbackCommand, FeedbackDto>
{
    public async Task<FeedbackDto> Handle(SubmitFeedbackCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Entities.Event), request.EventId);

        // Rule 9 - there is nothing to review until the event has actually happened.
        if (!FeedbackRules.IsEventReviewable(@event.Status))
        {
            throw new ConflictException(
                $"Feedback can only be left for a completed event. This event is {@event.Status}.");
        }

        // Rule 10 - only somebody who held a seat may review it. Read the status rather than
        // just the existence of a row, so a cancelled ticket does not earn a review.
        var ticketStatus = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.EventId == request.EventId && ticket.UserId == userId)
            .Select(ticket => (Domain.Enums.TicketStatus?)ticket.Status)
            .FirstOrDefaultAsync(cancellationToken);

        if (!FeedbackRules.HasAttendingTicket(ticketStatus))
        {
            throw new ForbiddenAccessException(
                "Only a participant who registered for this event can leave feedback.");
        }

        // One review per participant per event. The unique index on (event_id, user_id) is
        // the actual guarantee; this check exists to answer with 409 instead of a 500.
        var alreadySubmitted = await context.Feedbacks
            .AsNoTracking()
            .AnyAsync(f => f.EventId == request.EventId && f.UserId == userId, cancellationToken);

        if (alreadySubmitted)
        {
            throw new ConflictException("You have already left feedback for this event.");
        }

        var feedback = new FeedbackEntity
        {
            EventId = request.EventId,
            UserId = userId,
            Rating = request.Rating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedDate = clock.UtcNow
        };

        context.Feedbacks.Add(feedback);
        await context.SaveChangesAsync(cancellationToken);

        // The one row this module writes, and it cannot be taken back through the API: there
        // is no endpoint to edit or delete a review, so when an organizer disputes one this
        // is the only record of who left it and when.
        auditTrail.Record("FeedbackSubmitted", nameof(Domain.Entities.Feedback), feedback.Id);

        var userName = await context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.Name)
            .SingleAsync(cancellationToken);

        return new FeedbackDto(
            feedback.Id,
            feedback.EventId,
            feedback.UserId,
            userName,
            feedback.Rating,
            feedback.Comment,
            feedback.CreatedDate);
    }
}
