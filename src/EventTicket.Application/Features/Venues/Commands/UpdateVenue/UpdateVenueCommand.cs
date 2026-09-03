using EventTicket.Application.Features.Venues.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Venues.Commands.UpdateVenue;

/// <summary>
/// Corrects a venue. Shrinking one is the interesting case: events already standing there
/// were sized against the old number.
/// </summary>
public sealed record UpdateVenueCommand(
    Guid Id,
    string Name,
    string Address,
    string City,
    int Capacity) : IRequest<VenueDto>;
