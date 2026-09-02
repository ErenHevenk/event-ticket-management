using EventTicket.Application.Features.CheckIn.Dtos;
using MediatR;

namespace EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardMetrics;

/// <summary>
/// The initial counters for the organizer live dashboard. Subsequent updates arrive over
/// SignalR as the same <see cref="EventDashboardMetricsDto"/> shape.
/// </summary>
public sealed record GetEventDashboardMetricsQuery(Guid EventId)
    : IRequest<EventDashboardMetricsDto>;
