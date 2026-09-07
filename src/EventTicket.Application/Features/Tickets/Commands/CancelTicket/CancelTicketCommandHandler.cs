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
    IAuditTrail auditTrail,
    IEmailSender emailSender,
    IAppUrlProvider appUrls)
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

        // Captured rather than acted on immediately - the email below has to wait for the
        // commit two lines down the same way the registration one does (ADR-0306), and there
        // is nothing left to read from once this transaction has closed.
        (Ticket Ticket, string Email, string Name)? promotion = null;

        if (EventRules.IsRegistrationOpen(@event, clock.UtcNow))
        {
            var promoted = await context.WaitlistEntries
                .Where(entry => entry.EventId == ticket.EventId)
                .OrderBy(entry => entry.CreatedDate)
                .ThenBy(entry => entry.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (promoted is not null)
            {
                var issuedTicket = await TicketIssuer.IssueAsync(
                    context, ticketNumberGenerator, promoted.EventId, promoted.UserId,
                    clock.UtcNow, cancellationToken);
                context.WaitlistEntries.Remove(promoted);

                var promotedUser = await context.Users
                    .AsNoTracking()
                    .Where(user => user.Id == promoted.UserId)
                    .Select(user => new { user.Email, user.Name })
                    .SingleAsync(cancellationToken);

                promotion = (issuedTicket, promotedUser.Email, promotedUser.Name);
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

        if (promotion is { } p)
        {
            await emailSender.SendAsync(
                TicketConfirmationEmail.Build(
                    p.Email, p.Name, @event.Title, p.Ticket.Id, p.Ticket.TicketNumber,
                    wasPromoted: true, appUrls),
                cancellationToken);
        }
    }
}
