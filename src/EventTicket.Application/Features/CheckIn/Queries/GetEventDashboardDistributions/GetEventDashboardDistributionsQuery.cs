using EventTicket.Application.Features.CheckIn.Dtos;
using MediatR;

namespace EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardDistributions;

/// <summary>
/// Gender / age / nationality counts for the live dashboard pies. Accurate as of this
/// request: registration does not yet broadcast, so these numbers do not move with
/// <c>DashboardUpdated</c>.
/// </summary>
public sealed record GetEventDashboardDistributionsQuery(Guid EventId)
    : IRequest<EventDashboardDistributionsDto>;
