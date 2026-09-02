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
    ITicketNumberGenerator ticketNumberGenerator)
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

        var promoted = await context.WaitlistEntries
            .Where(entry => entry.EventId == ticket.EventId)
            .OrderBy(entry => entry.CreatedDate)
            .ThenBy(entry => entry.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (promoted is not null)
        {
            await TicketIssuer.IssueAsync(
                context, ticketNumberGenerator, promoted.EventId, promoted.UserId,
                clock.UtcNow, cancellationToken);
            context.WaitlistEntries.Remove(promoted);
        }

        // ticket.Version still carries the row the caller read. If a check-in landed on this
        // same ticket in between, the UPDATE matches zero rows and this throws
        // DbUpdateConcurrencyException, which the global handler already maps to 409 - and
        // rolls the promotion back with it, since it shares this transaction with the lock.
        await context.SaveChangesAsync(cancellationToken);
        await @lock.CommitAsync(cancellationToken);
    }
}
