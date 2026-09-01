using EventTicket.Application.Features.Venues.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Venues.Queries.GetVenueById;

/// <summary>One venue, for the edit form and for the capacity hint on the event form.</summary>
public sealed record GetVenueByIdQuery(Guid Id) : IRequest<VenueDto>;
