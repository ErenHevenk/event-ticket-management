using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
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
                // The cover, not the poster - see TicketDetailsDto.EventCoverImageUrl (#198).
                EventCoverImageUrl = ticket.Event!.CoverImageUrl,
                EventStatus = ticket.Event!.Status,
                VenueName = ticket.Event!.Venue!.Name,
                VenueAddress = ticket.Event!.Venue!.Address,
                VenueCity = ticket.Event!.Venue!.City,
                ticket.UserId,
                AccountName = ticket.User!.Name,
                ticket.AttendeeFirstName,
                ticket.AttendeeSurname,
                ticket.AttendeeDateOfBirth,
                ticket.AttendeeGender,
                ticket.AttendeeNationality,
                ticket.AttendeeIdNumber,
                ticket.TicketNumber,
                ticket.QrToken,
                ticket.Status,
                ticket.CreatedDate,
                ticket.PricePaid,
                ticket.PurchaseId
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Ticket), request.TicketId);

        if (ticket.UserId != userId)
        {
            throw new ForbiddenAccessException("You can only view your own ticket.");
        }

        // ADR-0511. The ticket row stays; the screen does not. A called-off event's ticket
        // answers the same 404 an unknown ticket gets.
        if (!EventRules.IsOnTheBoard(ticket.EventStatus))
        {
            throw new NotFoundException(nameof(Ticket), request.TicketId);
        }

        // Masked here, once the row is materialised - not inside the Select above. That
        // projection is translated to SQL, and a real Npgsql run cannot call an arbitrary
        // .NET method there the way the in-memory test provider would happily let it. See
        // docs/TESTING.md.
        return new TicketDetailsDto(
            ticket.Id,
            ticket.EventId,
            ticket.EventTitle,
            ticket.EventStartDate,
            ticket.EventCategory,
            ticket.EventCategorySlug,
            ticket.EventCoverImageUrl,
            ticket.VenueName,
            ticket.VenueAddress,
            ticket.VenueCity,
            ticket.TicketNumber,
            AttendeeNaming.Resolve(ticket.AttendeeFirstName, ticket.AttendeeSurname, ticket.AccountName),
            ticket.AttendeeDateOfBirth,
            ticket.AttendeeGender,
            ticket.AttendeeNationality,
            AttendeeIdentityMasking.MaskLast4(ticket.AttendeeIdNumber),
            qrCodeGenerator.ToPngDataUri(ticket.QrToken),
            ticket.Status,
            ticket.CreatedDate,
            ticket.PricePaid,
            ticket.PurchaseId);
    }
}
