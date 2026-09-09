using EventTicket.Application.Features.Cities.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Queries.GetEventCities;

/// <summary>
/// The provinces something is actually on in. Takes no arguments: it answers the same thing
/// for everybody, which is what lets it be read without an account.
/// </summary>
public sealed record GetEventCitiesQuery : IRequest<IReadOnlyList<CityDto>>;
