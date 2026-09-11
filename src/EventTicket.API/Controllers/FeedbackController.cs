using EventTicket.API.Common;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Feedback.Commands.SubmitFeedback;
using EventTicket.Application.Features.Feedback.Dtos;
using EventTicket.Application.Features.Feedback.Queries.GetEventFeedbacks;
using EventTicket.Application.Features.Feedback.Queries.GetEventFeedbackSummaryStats;
using EventTicket.Application.Features.Feedback.Queries.GetPublicEventFeedback;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

[Authorize]
[Route("api/events/{eventId:guid}/feedback")]
public sealed class FeedbackController : ApiControllerBase
{
    /// <summary>
    /// Leaves a rating and an optional comment on an attended event.
    /// The reviewer is taken from the token, not from the body.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.Participant)]
    [ProducesResponseType(typeof(FeedbackDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeedbackDto>> Submit(
        Guid eventId,
        [FromBody] SubmitFeedbackRequest request,
        CancellationToken cancellationToken)
    {
        var feedback = await Sender.Send(
            new SubmitFeedbackCommand(eventId, request.Rating, request.Comment),
            cancellationToken);

        return CreatedAtAction(nameof(GetAll), new { eventId }, feedback);
    }

    /// <summary>The comment list for the organizer of the event, newest first.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(PagedResult<FeedbackDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<FeedbackDto>>> GetAll(
        Guid eventId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new GetEventFeedbacksQuery(eventId, page, pageSize), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// The reviews underneath the event page: the numbers over every rating, and a page of
    /// the ones that carry a comment. <b>Open to anonymous callers</b>, which is what makes
    /// it a different endpoint from the organizer's list above rather than the same one with
    /// its role check removed - it carries a narrower shape, without the reviewer's id
    /// (ADR-0509).
    ///
    /// An event nobody has approved answers 404 here to everybody but its organizer and an
    /// admin, exactly as the event itself does.
    /// </summary>
    [HttpGet("public")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PublicEventFeedbackDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicEventFeedbackDto>> GetPublic(
        Guid eventId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new GetPublicEventFeedbackQuery(eventId, page, pageSize), cancellationToken);

        return Ok(result);
    }

    /// <summary>Response count, average rating and the star distribution.</summary>
    [HttpGet("summary")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(FeedbackSummaryStatsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FeedbackSummaryStatsDto>> GetSummary(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(
            new GetEventFeedbackSummaryStatsQuery(eventId), cancellationToken);

        return Ok(result);
    }
}

/// <summary>
/// The submit body. The event comes from the route and the reviewer from the token, so
/// neither of them is accepted here.
/// </summary>
public sealed record SubmitFeedbackRequest(int Rating, string? Comment);
