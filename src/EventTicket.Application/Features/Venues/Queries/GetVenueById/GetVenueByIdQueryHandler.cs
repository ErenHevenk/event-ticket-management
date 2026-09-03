using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Venues.Dtos;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Venues.Queries.GetVenueById;

public sealed class GetVenueByIdQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetVenueByIdQuery, VenueDto>
{
    public async Task<VenueDto> Handle(GetVenueByIdQuery request, CancellationToken cancellationToken)
    {
        return await context.Venues
            .AsNoTracking()
            .Where(venue => venue.Id == request.Id)
            .Select(venue => new VenueDto(venue.Id, venue.Name, venue.Address, venue.City, venue.Capacity))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Venue), request.Id);
    }
}
