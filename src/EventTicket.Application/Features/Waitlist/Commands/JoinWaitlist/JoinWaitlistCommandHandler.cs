using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets;
using EventTicket.Application.Features.Waitlist.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Waitlist.Commands.JoinWaitlist;

public sealed class JoinWaitlistCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<JoinWaitlistCommand, WaitlistEntryDto>
{
    public async Task<WaitlistEntryDto> Handle(JoinWaitlistCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.EventId);

        if (!EventRules.IsRegistrationOpen(@event, clock.UtcNow))
        {
            throw RegistrationConflicts.ForEvent(
                @event.Id, "Registration is not open for this event.",
                TicketErrorCodes.RegistrationNotOpen);
        }

        // ADR-0020 §3 / ADR-0307: promotion off this list is automatic and free (Cancel
        // TicketCommandHandler), with no checkout step in between. Letting somebody queue for
        // a priced event here would hand them a ticket the moment one opens up, carrying a
        // PricePaid nobody actually paid - the same gap RegisterForEventCommandHandler closes
        // on the direct path, one step earlier.
        if (@event.Price > 0)
        {
            throw new ConflictException(
                "This event is not free. Buy a ticket from checkout.",
                TicketErrorCodes.EventNotFree);
        }

        // The specific reasons first, same ordering discipline as RegisterForEventCommandHandler
        // - a participant who already holds a ticket, or is already waiting, hears the precise
        // reason rather than a generic one.
        var alreadyHasTicket = await context.Tickets
            .AnyAsync(
                ticket => ticket.EventId == request.EventId
                    && ticket.UserId == userId
                    && ticket.Status != TicketStatus.Cancelled,
                cancellationToken);

        if (alreadyHasTicket)
        {
            throw new ConflictException("You already have a ticket for this event.");
        }

        var alreadyWaiting = await context.WaitlistEntries
            .AnyAsync(entry => entry.EventId == request.EventId && entry.UserId == userId, cancellationToken);

        if (alreadyWaiting)
        {
            throw new ConflictException(
                "You are already on the waitlist for this event.",
                WaitlistErrorCodes.AlreadyWaiting);
        }

        var occupiedSeats = await context.Tickets
            .Where(ticket => ticket.EventId == request.EventId && ticket.Status != TicketStatus.Cancelled)
            .CountAsync(cancellationToken);

        if (!WaitlistRules.IsFull(@event.Capacity, occupiedSeats))
        {
            throw new ConflictException("This event is not full. Register instead of joining the waitlist.");
        }

        var aheadCount = await context.WaitlistEntries
            .CountAsync(entry => entry.EventId == request.EventId, cancellationToken);

        var entry = new WaitlistEntry
        {
            EventId = request.EventId,
            UserId = userId,
            CreatedDate = clock.UtcNow
        };

        context.WaitlistEntries.Add(entry);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (WaitlistPersistenceConflicts.MapDuplicateJoinRace(ex) is { } conflict)
        {
            // The sequential check above already tried to catch this - it just lost a race to
            // a second join for the same event and user. ux_waitlist_entries_event_user is
            // what actually makes a second row impossible; this only makes sure the loser
            // hears the same sentence the sequential path would have given them.
            throw conflict;
        }

        return new WaitlistEntryDto(
            @event.Id,
            @event.Title,
            @event.StartDate,
            aheadCount + 1,
            entry.CreatedDate);
    }
}
