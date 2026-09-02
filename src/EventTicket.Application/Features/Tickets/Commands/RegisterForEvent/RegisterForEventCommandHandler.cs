using System.Security.Cryptography;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;

public sealed class RegisterForEventCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    IEventCapacityLock capacityLock,
    IQrCodeGenerator qrCodeGenerator,
    ITicketNumberGenerator ticketNumberGenerator)
    : IRequestHandler<RegisterForEventCommand, TicketDetailsDto>
{
    public async Task<TicketDetailsDto> Handle(RegisterForEventCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // Drawn before the lock below: a ticket number depends on nothing the lock protects,
        // so checking it here keeps that round trip out of the one critical section every
        // registration for this event has to wait its turn through.
        var ticketNumber = await GenerateUniqueTicketNumberAsync(clock.UtcNow, cancellationToken);

        // Rule 4: the event row stays locked from here until the commit below, so no other
        // registration for it can slip a ticket in between the count and the insert.
        await using var @lock = await capacityLock.AcquireAsync(request.EventId, cancellationToken);

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.EventId);

        // Rules 1 and 8 - a draft a participant should never have seen is refused the same
        // way a closed registration window is, rather than confirming the event exists.
        if (!EventRules.IsRegistrationOpen(@event, clock.UtcNow))
        {
            throw new ConflictException("Registration is not open for this event.");
        }

        // Rule 5 - decided here for a clean, specific 409; ux_tickets_event_user_active
        // guarantees it even where this check and another request race each other. Checked
        // before capacity so a participant who already holds the event's last seat is told
        // they're already registered, not that the event is full.
        var alreadyRegistered = await context.Tickets
            .AnyAsync(
                ticket => ticket.EventId == request.EventId
                    && ticket.UserId == userId
                    && ticket.Status != TicketStatus.Cancelled,
                cancellationToken);

        if (alreadyRegistered)
        {
            throw new ConflictException("You already have a ticket for this event.");
        }

        var occupiedSeats = await context.Tickets
            .Where(ticket => ticket.EventId == request.EventId && ticket.Status != TicketStatus.Cancelled)
            .CountAsync(cancellationToken);

        if (!TicketRules.HasSeatsLeft(@event.Capacity, occupiedSeats))
        {
            throw new ConflictException("This event is fully booked.");
        }

        var ticket = new Ticket
        {
            EventId = request.EventId,
            UserId = userId,
            TicketNumber = ticketNumber,
            QrToken = GenerateQrToken(),
            CreatedDate = clock.UtcNow
        };

        context.Tickets.Add(ticket);
        await context.SaveChangesAsync(cancellationToken);
        await @lock.CommitAsync(cancellationToken);

        var attendeeName = await context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.Name)
            .SingleAsync(cancellationToken);

        return new TicketDetailsDto(
            ticket.Id,
            ticket.EventId,
            @event.Title,
            @event.StartDate,
            ticket.TicketNumber,
            attendeeName,
            qrCodeGenerator.ToPngDataUri(ticket.QrToken),
            ticket.Status,
            ticket.CreatedDate);
    }

    private const int MaxTicketNumberAttempts = 5;

    /// <summary>
    /// The generator draws from a 1,000,000-number space per year, which collides often enough
    /// over a real year of traffic to be worth checking rather than trusting: at 1,000 tickets
    /// issued in one year, birthday-paradox odds put a collision at roughly 39%. Checked here
    /// so a collision against an already-committed ticket costs a retry instead of surfacing
    /// as a 409 that blames the participant for someone else's number - which is the case that
    /// actually happens. The unique index is still the actual guarantee - see ADR-0011 - and
    /// it is not only a backstop: check-then-insert leaves a window between two concurrent
    /// registrations for two different events (the capacity lock only serialises one event at
    /// a time), so this reduces that 409 to a one-in-a-million-scale accident almost never
    /// observed in practice, rather than removing it outright.
    /// </summary>
    private async Task<string> GenerateUniqueTicketNumberAsync(
        DateTimeOffset issuedAt, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxTicketNumberAttempts; attempt++)
        {
            var candidate = ticketNumberGenerator.Generate(issuedAt);

            var taken = await context.Tickets
                .AnyAsync(ticket => ticket.TicketNumber == candidate, cancellationToken);

            if (!taken)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"Could not generate a unique ticket number after {MaxTicketNumberAttempts} attempts.");
    }

    /// <summary>
    /// The opaque secret the QR image encodes: 256 bits from a CSPRNG, never derived from the
    /// ticket number, so reading one tells you nothing about the other.
    /// </summary>
    private static string GenerateQrToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
