using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Commands.SubmitForApproval;

public sealed class SubmitForApprovalCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IRowLock rowLock,
    IAuditTrail auditTrail)
    : IRequestHandler<SubmitForApprovalCommand, EventDetailDto>
{
    public async Task<EventDetailDto> Handle(SubmitForApprovalCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // A second, account-level moderation gate ahead of Rule 11 below: a freshly
        // self-registered organizer can draft, but not put anything in front of an Admin,
        // until an Admin has approved the account itself. This depends only on the caller,
        // not on the event, so it is checked before any lookup or lock is taken - a
        // submission that can never succeed should not pay for either. Admin is never gated
        // by it.
        if (currentUser.Role is UserRole.Organizer && !currentUser.IsApproved)
        {
            throw new ForbiddenAccessException(
                "Your organizer account is pending admin approval, so events can't be submitted yet.");
        }

        // Which room to lock has to be known before the lock can be taken, so this read is
        // outside it. Everything the decision rests on is read again inside.
        var venueId = await context.Events
            .AsNoTracking()
            .Where(e => e.Id == request.Id)
            .Select(e => (Guid?)e.VenueId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.Id);

        // Submitting is the moment the room is claimed, so the check and the claim have to be
        // one atomic act. Without this, two organizers submitting overlapping drafts into the
        // same room at the same instant both read "no conflict" and both take the room.
        // See ADR-0203, and ADR-0206 for why this is here rather than in the approval.
        await using var claim = await rowLock.OnVenueAsync(venueId, cancellationToken);

        var @event = await context.Events
            .SingleOrDefaultAsync(e => e.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.Id);

        if (@event.VenueId != venueId)
        {
            // The event was moved to another room between the two reads, so the lock is on
            // the wrong one. Refusing is safe and retrying immediately succeeds.
            throw new ConflictException(
                "This event was moved to another venue while it was being submitted. Try again.");
        }

        // Rule 11.
        if (currentUser.Role is not { } role || !EventRules.CanBeManagedBy(@event, userId, role))
        {
            throw new ForbiddenAccessException("You can only manage your own events.");
        }

        if (!EventRules.CanTransitionTo(@event.Status, EventStatus.PendingApproval))
        {
            throw new ConflictException($"A {@event.Status} event cannot be submitted for approval.");
        }

        // The create and update validators already refuse an incoherent schedule, so this is
        // a second line rather than the first. It is cheap, and it is the check that would
        // catch a row written by a migration, a seeder or psql.
        if (!EventRules.HasCoherentSchedule(@event))
        {
            throw new ConflictException(
                "This event's dates are inconsistent. Fix them before publishing it.");
        }

        var venue = await context.Venues
            .AsNoTracking()
            .SingleAsync(v => v.Id == @event.VenueId, cancellationToken);

        // Rule 3, at the moment the rule is written about.
        if (!EventRules.FitsInVenue(@event.Capacity, venue.Capacity))
        {
            throw new ConflictException(
                $"{venue.Name} holds {venue.Capacity} people, so an event for {@event.Capacity} cannot be published there.");
        }

        // A draft does not reserve the room, so two drafts for the same evening are allowed
        // to exist. Whoever submits first takes it, and the second one is refused here -
        // even if the two arrive at the same instant, because of the lock above.
        var conflict = await VenueAvailability.FindConflictAsync(
            context, @event.VenueId, @event.StartDate, @event.EndDate,
            excludingEventId: @event.Id, cancellationToken);

        if (conflict is not null)
        {
            throw new ConflictException(
                $"{venue.Name} is already taken by '{conflict.Title}' from " +
                $"{conflict.StartDate:u} to {conflict.EndDate:u}.");
        }

        @event.Status = EventStatus.PendingApproval;

        // A resubmission is a fresh request, so the reason the last one came back stops
        // describing the event. The audit trail is where the history of that lives.
        @event.RejectionReason = null;

        // The moment the room is actually claimed, and the one worth being able to explain
        // afterwards: it is what turns "two organizers both wanted Saturday" into "this one
        // took it, at this time".
        auditTrail.Record("EventSubmittedForApproval", nameof(Event), @event.Id);

        await context.SaveChangesAsync(cancellationToken);
        await claim.CommitAsync(cancellationToken);

        return await context.Events
            .AsNoTracking()
            .Where(e => e.Id == @event.Id)
            .Select(EventProjections.ToDetail)
            .SingleAsync(cancellationToken);
    }
}
