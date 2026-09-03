using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Venues.Dtos;
using EventTicket.Domain.Entities;
using MediatR;

namespace EventTicket.Application.Features.Venues.Commands.CreateVenue;

public sealed class CreateVenueCommandHandler(IApplicationDbContext context)
    : IRequestHandler<CreateVenueCommand, VenueDto>
{
    public async Task<VenueDto> Handle(CreateVenueCommand request, CancellationToken cancellationToken)
    {
        // Two venues may legitimately share an address - the seed data has two rooms in one
        // building - so the name is not treated as unique and nothing is rejected here.
        var venue = new Venue
        {
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            City = request.City.Trim(),
            Capacity = request.Capacity
        };

        context.Venues.Add(venue);
        await context.SaveChangesAsync(cancellationToken);

        return new VenueDto(venue.Id, venue.Name, venue.Address, venue.City, venue.Capacity);
    }
}
