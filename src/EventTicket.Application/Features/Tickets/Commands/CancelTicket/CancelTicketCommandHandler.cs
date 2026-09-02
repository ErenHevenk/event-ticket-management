using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Commands.CancelTicket;

public sealed class CancelTicketCommandHandler(
    IApplicationDbContext context, ICurrentUser currentUser, IAuditTrail auditTrail)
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

        ticket.Status = TicketStatus.Cancelled;

        // ticket.Version carries the row the caller read. If a check-in landed on this same
        // ticket in between, the UPDATE matches zero rows and this throws
        // DbUpdateConcurrencyException, which the global handler already maps to 409 - and
        // AuditLoggingBehavior never persists an entry recorded before a request that threw.
        await context.SaveChangesAsync(cancellationToken);

        // The row still exists as a Cancelled ticket rather than being deleted, but "when was
        // it given back" is exactly what an organizer disputing a no-show needs on record.
        auditTrail.Record("TicketCancelled", nameof(Ticket), ticket.Id);
    }
}
