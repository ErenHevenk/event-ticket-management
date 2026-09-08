using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Common;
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
    IRowLock rowLock,
    IQrCodeGenerator qrCodeGenerator,
    ITicketNumberGenerator ticketNumberGenerator,
    IAuditTrail auditTrail,
    IEmailSender emailSender,
    IAppUrlProvider appUrls)
    : IRequestHandler<RegisterForEventCommand, TicketDetailsDto>
{
    public async Task<TicketDetailsDto> Handle(RegisterForEventCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // #76's gate: nobody registers for anything - themselves or a friend - until their
        // own profile is complete. Checked first and outside the event lock below: it is a
        // fact about the caller, not the event, so it costs nothing to refuse before a lock
        // is even taken.
        var registrant = await context.Users
            .AsNoTracking()
            .SingleAsync(user => user.Id == userId, cancellationToken);

        if (!ProfileRules.IsComplete(registrant))
        {
            throw new ConflictException("Complete your profile before registering for an event.");
        }

        // Rule 4: the event row stays locked from here until the commit below, so no other
        // registration for it can slip a ticket in between the count and the insert.
        await using var @lock = await rowLock.OnEventAsync(request.EventId, cancellationToken);

        var @event = await context.Events
            .AsNoTracking()
            .Include(e => e.Category)
            // The venue comes back with it because the ticket this returns carries where to go,
            // and a participant who has just registered should not have to open a second screen
            // to find out.
            .Include(e => e.Venue)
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

        var ticket = await TicketIssuer.IssueAsync(
            context, ticketNumberGenerator, request.EventId, userId, clock.UtcNow, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        await @lock.CommitAsync(cancellationToken);

        // A ticket cannot be un-issued through the API - cancelling leaves a Cancelled row,
        // not a deleted one - so this is the only record of who claimed the seat and when.
        auditTrail.Record("TicketRegistered", nameof(Ticket), ticket.Id);

        // After the commit, not before it (ADR-0307) - a participant told "you have a ticket"
        // by an email that then rolled back with the transaction would be worse than no email
        // at all. One entry today - this endpoint issues exactly one ticket - but
        // BuildForRegistration takes the list because a party of friends (ADR-0306) issues
        // several from the same call, and one email listing all of them beats one per ticket.
        await emailSender.SendAsync(
            TicketConfirmationEmail.BuildForRegistration(
                registrant.Email, registrant.Name, @event.Title,
                [(ticket.Id, ticket.TicketNumber)], appUrls),
            cancellationToken);

        return new TicketDetailsDto(
            ticket.Id,
            ticket.EventId,
            @event.Title,
            @event.StartDate,
            @event.Category!.Name,
            @event.Category!.Slug,
            @event.Venue!.Name,
            @event.Venue!.Address,
            @event.Venue!.City,
            ticket.TicketNumber,
            registrant.Name,
            qrCodeGenerator.ToPngDataUri(ticket.QrToken),
            ticket.Status,
            ticket.CreatedDate);
    }
}
