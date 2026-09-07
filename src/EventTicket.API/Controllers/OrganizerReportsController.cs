using EventTicket.API.Common;
using EventTicket.Application.Features.Reports.Dtos;
using EventTicket.Application.Features.Reports.Queries.GetOrganizerReport;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// Totals across every event the caller runs. Its own file so Intern 2's event CRUD does not
/// collide with this, the same reasoning <c>EventDashboardController</c> already states.
/// </summary>
[Authorize]
[Route("api/organizer-reports")]
public sealed class OrganizerReportsController : ApiControllerBase
{
    /// <summary>
    /// Event count, ticket and check-in totals, average occupancy and rating, gross
    /// taken, a per-category breakdown, and a per-event breakdown.
    /// <b>The organizer's own events, or every event for an Admin.</b>
    /// </summary>
    [HttpGet]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(OrganizerReportDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OrganizerReportDto>> Get(CancellationToken cancellationToken)
    {
        var report = await Sender.Send(new GetOrganizerReportQuery(), cancellationToken);

        return Ok(report);
    }
}
