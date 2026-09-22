using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Enums;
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

        var rows = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.UserId == userId
                && ticket.Event!.Status != EventStatus.Cancelled)
            .OrderByDescending(ticket => ticket.CreatedDate)
            .Select(ticket => new
            {
                ticket.Id,
                ticket.EventId,
                EventTitle = ticket.Event!.Title,
                EventStartDate = ticket.Event!.StartDate,
                EventCoverImageUrl = ticket.Event!.CoverImageUrl,
                EventStatus = ticket.Event!.Status,
                AccountName = ticket.User!.Name,
                ticket.AttendeeFirstName,
                ticket.AttendeeSurname,
                ticket.TicketNumber,
                ticket.Status,
                ticket.CreatedDate
            })
            .ToListAsync(cancellationToken);

        // The name fallback runs here, in memory, after the SQL projection above rather than
        // inside it - see GetTicketDetailsQueryHandler for why that split matters against a
        // real provider.
        return rows
            .Select(row => new TicketListItemDto(
                row.Id,
                row.EventId,
                row.EventTitle,
                row.EventStartDate,
                row.EventCoverImageUrl,
                row.EventStatus,
                row.TicketNumber,
                AttendeeNaming.Resolve(row.AttendeeFirstName, row.AttendeeSurname, row.AccountName),
                row.Status,
                row.CreatedDate))
            .ToList();
    }
}
