using EventTicket.API.Common;
using EventTicket.Application.Features.Waitlist.Commands.JoinWaitlist;
using EventTicket.Application.Features.Waitlist.Commands.LeaveWaitlist;
using EventTicket.Application.Features.Waitlist.Dtos;
using EventTicket.Application.Features.Waitlist.Queries.GetMyWaitlistEntries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EventTicket.API.Controllers;

/// <summary>
/// Joining, leaving, and reading the caller's own waitlist entries. Every action acts on the
/// caller's own entries; nothing takes a user id from the request.
/// </summary>
[Authorize(Roles = Roles.Participant)]
public sealed class WaitlistController : ApiControllerBase
{
    /// <summary>Joins the waitlist for a full event.</summary>
    [HttpPost("events/{eventId:guid}/waitlist")]
    [EnableRateLimiting(RateLimiterPolicies.Waitlist)]
    [ProducesResponseType(typeof(WaitlistEntryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<WaitlistEntryDto>> Join(Guid eventId, CancellationToken cancellationToken)
    {
        var entry = await Sender.Send(new JoinWaitlistCommand(eventId), cancellationToken);

        return CreatedAtAction(nameof(GetMine), null, entry);
    }

    /// <summary>Every waitlist the caller is on, newest join first.</summary>
    [HttpGet("waitlist/mine")]
    [ProducesResponseType(typeof(IReadOnlyCollection<WaitlistEntryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<WaitlistEntryDto>>> GetMine(
        CancellationToken cancellationToken)
    {
        var entries = await Sender.Send(new GetMyWaitlistEntriesQuery(), cancellationToken);

        return Ok(entries);
    }

    /// <summary>Gives up a waitlist seat.</summary>
    [HttpDelete("events/{eventId:guid}/waitlist")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Leave(Guid eventId, CancellationToken cancellationToken)
    {
        await Sender.Send(new LeaveWaitlistCommand(eventId), cancellationToken);

        return NoContent();
    }
}
