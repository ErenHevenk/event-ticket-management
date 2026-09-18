using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Queries.GetTrendingEvents;

/// <summary>
/// The most-favourited published events, most first. <see cref="Take"/> is clamped rather
/// than validated - a caller asking for an unreasonable number gets a reasonable one back
/// rather than a 400, the same tolerance a read-only, anonymous-open endpoint gives its other
/// query parameters elsewhere (compare <c>GetEventCitiesQuery</c>, which takes none at all).
/// </summary>
public sealed record GetTrendingEventsQuery(int Take = 12) : IRequest<IReadOnlyList<TrendingEventDto>>;
