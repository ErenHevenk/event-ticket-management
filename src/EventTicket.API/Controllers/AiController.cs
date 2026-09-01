using EventTicket.API.Common;
using EventTicket.Application.Features.Ai.Commands.GenerateAiDescription;
using EventTicket.Application.Features.Ai.Commands.SummarizeAiFeedbacks;
using EventTicket.Application.Features.Ai.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// The assist endpoints.
///
/// Both of them answer 200 whether or not the provider came through: an assist that failed
/// is reported in the body as Success=false with a reason, and the screen shows a note
/// beside a form that still works. A 5xx here would be wrong, because nothing the user
/// asked for has actually broken.
///
/// Neither endpoint accepts a prompt. The caller sends the fields of the form it is on, and
/// the wording of the request is decided in the backend.
/// </summary>
[Authorize(Roles = Roles.OrganizerOrAdmin)]
[Route("api/ai")]
public sealed class AiController : ApiControllerBase
{
    /// <summary>
    /// Drafts a description from the event fields an organizer has filled in so far.
    /// Nothing is saved: the text goes back to the form for the organizer to edit, discard
    /// or accept, and the event is stored only when they submit it themselves.
    /// </summary>
    [HttpPost("event-description")]
    [ProducesResponseType(typeof(AiAssistResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AiAssistResponseDto>> GenerateEventDescription(
        [FromBody] GenerateAiDescriptionCommand command,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(command, cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Summarises the comments left on one event for its organizer. The comments themselves
    /// are untouched and remain readable in full on the feedback screen.
    /// </summary>
    [HttpPost("events/{eventId:guid}/feedback-summary")]
    [ProducesResponseType(typeof(AiAssistResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AiAssistResponseDto>> SummarizeFeedbacks(
        Guid eventId,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(
            new SummarizeAiFeedbacksCommand(eventId), cancellationToken);

        return Ok(result);
    }
}
