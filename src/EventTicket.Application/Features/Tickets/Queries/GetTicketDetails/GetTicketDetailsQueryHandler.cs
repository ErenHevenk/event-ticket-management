using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Tickets.Queries.GetTicketDetails;

public sealed class GetTicketDetailsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IQrCodeGenerator qrCodeGenerator)
    : IRequestHandler<GetTicketDetailsQuery, TicketDetailsDto>
{
    public async Task<TicketDetailsDto> Handle(GetTicketDetailsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var ticket = await context.Tickets
            .AsNoTracking()
            .Where(ticket => ticket.Id == request.TicketId)
            .Select(ticket => new
            {
                ticket.Id,
                ticket.EventId,
                EventTitle = ticket.Event!.Title,
                EventStartDate = ticket.Event!.StartDate,
                EventCategory = ticket.Event!.Category!.Name,
                EventCategorySlug = ticket.Event!.Category!.Slug,
                VenueName = ticket.Event!.Venue!.Name,
                VenueAddress = ticket.Event!.Venue!.Address,
                VenueCity = ticket.Event!.Venue!.City,
                ticket.UserId,
                AttendeeName = ticket.User!.Name,
                ticket.TicketNumber,
                ticket.QrToken,
                ticket.Status,
                ticket.CreatedDate
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Ticket), request.TicketId);

        if (ticket.UserId != userId)
        {
            throw new ForbiddenAccessException("You can only view your own ticket.");
        }

        return new TicketDetailsDto(
            ticket.Id,
            ticket.EventId,
            ticket.EventTitle,
            ticket.EventStartDate,
            ticket.EventCategory,
            ticket.EventCategorySlug,
            ticket.VenueName,
            ticket.VenueAddress,
            ticket.VenueCity,
            ticket.TicketNumber,
            ticket.AttendeeName,
            qrCodeGenerator.ToPngDataUri(ticket.QrToken),
            ticket.Status,
            ticket.CreatedDate);
    }
}
