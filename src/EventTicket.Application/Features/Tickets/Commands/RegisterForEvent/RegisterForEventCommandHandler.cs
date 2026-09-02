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
    IQrCodeGenerator qrCodeGenerator)
    : IRequestHandler<RegisterForEventCommand, TicketDetailsDto>
{
    public async Task<TicketDetailsDto> Handle(RegisterForEventCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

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
            TicketNumber = GenerateTicketNumber(clock.UtcNow),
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

    /// <summary>"EVT-2026-482913" - readable on a printed page, not a lookup key.</summary>
    private static string GenerateTicketNumber(DateTimeOffset issuedAt) =>
        $"EVT-{issuedAt.Year}-{RandomNumberGenerator.GetInt32(0, 1_000_000):D6}";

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
