using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Commands.CancelTicket;

public sealed class CancelTicketCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock,
    IRowLock rowLock,
    ITicketNumberGenerator ticketNumberGenerator,
    IAuditTrail auditTrail)
    : IRequestHandler<CancelTicketCommand>
{
    public async Task Handle(CancelTicketCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var ticket = await context.Tickets
            .SingleOrDefaultAsync(ticket => ticket.Id == request.TicketId, cancellationToken)
            ?? throw new NotFoundException(nameof(Ticket), request.TicketId);

        if (ticket.UserId != userId)
        {
            throw new ForbiddenAccessException("You can only cancel your own ticket.");
        }

        if (!TicketRules.CanBeCancelled(ticket.Status))
        {
            throw new ConflictException($"A ticket that is {ticket.Status} can no longer be cancelled.");
        }

        // Ownership and status are single-row concerns, checked above with no lock. Only the
        // promotion decision below needs the event serialized against another cancellation on
        // it - see ADR-0302.
        await using var @lock = await rowLock.OnEventAsync(ticket.EventId, cancellationToken);

        ticket.Status = TicketStatus.Cancelled;

        // Rule 8, on the way out as well as the way in: JoinWaitlistCommandHandler already
        // refuses a join once registration closes, but that alone doesn't stop a promotion -
        // without this check, a cancellation on a Completed, Cancelled or RegistrationClosed
        // event (or one simply past its registration window) hands out a fresh Active ticket
        // for an event nobody can still register for, which then passes the feedback module's
        // "did they hold a ticket" check for an event they were never actually registered to.
        var @event = await context.Events
            .AsNoTracking()
            .SingleAsync(e => e.Id == ticket.EventId, cancellationToken);

        if (EventRules.IsRegistrationOpen(@event, clock.UtcNow))
        {
            var promoted = await context.WaitlistEntries
                .Where(entry => entry.EventId == ticket.EventId)
                .OrderBy(entry => entry.CreatedDate)
                .ThenBy(entry => entry.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (promoted is not null)
            {
                // The promotion is free registration's own continuation (ADR-0302), not a
                // second issuing path - it carries the event's current price the same way
                // RegisterForEventCommandHandler does, which is 0 today since a priced event
                // has no free path to have joined the waitlist from in the first place.
                await TicketIssuer.IssueAsync(
                    context, ticketNumberGenerator, promoted.EventId, promoted.UserId,
                    clock.UtcNow, cancellationToken, pricePaid: @event.Price);
                context.WaitlistEntries.Remove(promoted);
            }
        }

        // ticket.Version still carries the row the caller read. If a check-in landed on this
        // same ticket in between, the UPDATE matches zero rows and this throws
        // DbUpdateConcurrencyException, which the global handler already maps to 409 - and
        // rolls the promotion back with it, since it shares this transaction with the lock, and
        // AuditLoggingBehavior never persists an entry recorded before a request that threw.
        await context.SaveChangesAsync(cancellationToken);
        await @lock.CommitAsync(cancellationToken);

        // The row still exists as a Cancelled ticket rather than being deleted, but "when was
        // it given back" is exactly what an organizer disputing a no-show needs on record.
        auditTrail.Record("TicketCancelled", nameof(Ticket), ticket.Id);
    }
}
