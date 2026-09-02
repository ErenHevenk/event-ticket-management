using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Queries.GetUserTickets;

public sealed class GetUserTicketsQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<GetUserTicketsQuery, IReadOnlyCollection<TicketListItemDto>>
{
    public async Task<IReadOnlyCollection<TicketListItemDto>> Handle(
        GetUserTicketsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        return await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.UserId == userId)
            .OrderByDescending(ticket => ticket.CreatedDate)
            .Select(ticket => new TicketListItemDto(
                ticket.Id,
                ticket.EventId,
                ticket.Event!.Title,
                ticket.Event!.StartDate,
                ticket.TicketNumber,
                ticket.Status,
                ticket.CreatedDate))
            .ToListAsync(cancellationToken);
    }
}
