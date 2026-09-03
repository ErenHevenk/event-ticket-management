using EventTicket.Application.Features.Venues.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Venues.Commands.CreateVenue;

/// <summary>Adds a place events can be held in. Part of the base vocabulary, so admin only.</summary>
public sealed record CreateVenueCommand(
    string Name,
    string Address,
    string City,
    int Capacity) : IRequest<VenueDto>;
