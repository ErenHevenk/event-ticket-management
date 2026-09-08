using EventTicket.Application.Features.Cities.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Cities.Queries.GetCities;

/// <summary>
/// The 81 provinces, in plate-code order. Not paged and not filtered: it is the contents of
/// a picker, and the whole list is 81 rows.
/// </summary>
public sealed record GetCitiesQuery : IRequest<IReadOnlyList<CityDto>>;
