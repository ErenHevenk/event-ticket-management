using EventTicket.Application.Features.CheckIn.Dtos;
using MediatR;

namespace EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardRevenue;

/// <summary>
/// Seats held and gross taken for one event. Accurate as of this request: registration
/// does not yet broadcast, so these numbers do not move with <c>DashboardUpdated</c>.
/// </summary>
public sealed record GetEventDashboardRevenueQuery(Guid EventId)
    : IRequest<EventDashboardRevenueDto>;
