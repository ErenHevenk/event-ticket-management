using EventTicket.API.Common;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Organizers.Commands.ApproveOrganizer;
using EventTicket.Application.Features.Organizers.Dtos;
using EventTicket.Application.Features.Organizers.Queries.GetOrganizers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// The Admin's organizer directory: who has registered, and who is still waiting to be
/// approved. Separate from <c>EventsController</c>'s approval endpoints on purpose - those
/// approve an <b>event</b> (ADR-0016); these approve an <b>account</b>, a different decision
/// with a different queue.
/// </summary>
[Authorize(Roles = Roles.Admin)]
[Route("api/organizers")]
public sealed class OrganizersController : ApiControllerBase
{
    /// <summary>Every Organizer account, newest-pending-first. Omit <c>isApproved</c> to see everybody.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<OrganizerListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<OrganizerListItemDto>>> GetOrganizers(
        [FromQuery] bool? isApproved = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(new GetOrganizersQuery(isApproved, page, pageSize), cancellationToken);

        return Ok(result);
    }

    /// <summary>Lets the account submit events for approval. Idempotent.</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType(typeof(OrganizerListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrganizerListItemDto>> Approve(
        Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new ApproveOrganizerCommand(id), cancellationToken);

        return Ok(result);
    }
}
