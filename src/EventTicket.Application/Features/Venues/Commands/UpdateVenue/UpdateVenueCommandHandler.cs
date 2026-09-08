using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Venues.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Venues.Commands.UpdateVenue;

public sealed class UpdateVenueCommandHandler(IApplicationDbContext context)
    : IRequestHandler<UpdateVenueCommand, VenueDto>
{
    public async Task<VenueDto> Handle(UpdateVenueCommand request, CancellationToken cancellationToken)
    {
        var venue = await context.Venues
            .SingleOrDefaultAsync(v => v.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Venue), request.Id);

        // Rule 3 has to keep holding after the edit, not only at the moment an event is
        // published. A cancelled event is not standing there any more, so it does not pin
        // the capacity; everything else does.
        var largestScheduledEventCapacity = await context.Events
            .AsNoTracking()
            .Where(e => e.VenueId == venue.Id && e.Status != EventStatus.Cancelled)
            .Select(e => (int?)e.Capacity)
            .MaxAsync(cancellationToken) ?? 0;

        if (!VenueRules.CanResizeTo(request.Capacity, largestScheduledEventCapacity))
        {
            throw new ConflictException(
                $"This venue holds an event for {largestScheduledEventCapacity} people, " +
                $"so its capacity cannot be reduced to {request.Capacity}.");
        }

        venue.Name = request.Name.Trim();
        venue.Address = request.Address.Trim();
        // The canonical spelling - see CreateVenueCommandHandler.
        venue.City = TurkiyeProvinces.CanonicalName(request.City)!;
        venue.Capacity = request.Capacity;

        await context.SaveChangesAsync(cancellationToken);

        return new VenueDto(venue.Id, venue.Name, venue.Address, venue.City, venue.Capacity);
    }
}
