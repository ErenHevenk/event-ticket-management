using EventTicket.API.Common;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardDistributions;
using EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardMetrics;
using EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardRevenue;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// The initial counters for the live dashboard. Pushes after that travel over SignalR.
/// Distributions and revenue are separate page-load HTTP calls — they do not ride
/// <c>DashboardUpdated</c>. Kept off <c>EventsController</c> so Intern 2's event CRUD
/// does not collide with this file.
/// </summary>
[Authorize]
[Route("api/events/{eventId:guid}/dashboard")]
public sealed class EventDashboardController : ApiControllerBase
{
    /// <summary>
    /// Capacity, tickets issued, checked-in, remaining, occupancy, and the recent feed.
    /// <b>The organizer of that event, or an Admin.</b>
    /// </summary>
    [HttpGet]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDashboardMetricsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventDashboardMetricsDto>> Get(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var metrics = await Sender.Send(
            new GetEventDashboardMetricsQuery(eventId), cancellationToken);

        return Ok(metrics);
    }

    /// <summary>
    /// Gender, age and nationality pies for this event. A chart is present only when that
    /// metric is among the fields registration collected. Accurate as of this request —
    /// registration does not broadcast yet.
    /// <b>The organizer of that event, or an Admin.</b>
    /// </summary>
    [HttpGet("distributions")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDashboardDistributionsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventDashboardDistributionsDto>> GetDistributions(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var distributions = await Sender.Send(
            new GetEventDashboardDistributionsQuery(eventId), cancellationToken);

        return Ok(distributions);
    }

    /// <summary>
    /// Tickets still holding a seat, and what they paid. Accurate as of this request —
    /// registration does not broadcast yet, so this does not move with
    /// <c>DashboardUpdated</c>. A cancelled ticket is not sold and is not revenue.
    /// <b>The organizer of that event, or an Admin.</b>
    /// </summary>
    [HttpGet("revenue")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDashboardRevenueDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventDashboardRevenueDto>> GetRevenue(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var revenue = await Sender.Send(
            new GetEventDashboardRevenueQuery(eventId), cancellationToken);

        return Ok(revenue);
    }
}
