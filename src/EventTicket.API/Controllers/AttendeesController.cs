using EventTicket.API.Common;
using EventTicket.Application.Features.Tickets.Queries.GetEventAttendeesExport;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// The organizer's own attendee list, as a file rather than JSON. Kept off
/// <c>TicketsController</c> so its class-level participant-only authorization does not have to
/// coexist with an organizer-only action on the same controller.
/// </summary>
[Authorize]
[Route("api/events/{eventId:guid}/attendees")]
public sealed class AttendeesController : ApiControllerBase
{
    /// <summary>
    /// Every ticket for the event as a CSV download - <b>the organizer who runs it, or an
    /// Admin.</b> The first non-JSON response in this API.
    /// </summary>
    [HttpGet("export")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Export(Guid eventId, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new GetEventAttendeesExportQuery(eventId), cancellationToken);

        return File(result.Content, "text/csv", result.FileName);
    }
}
