using EventTicket.API.Common;
using EventTicket.Application.Features.Tickets.Commands.CancelTicket;
using EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Application.Features.Tickets.Queries.GetTicketDetails;
using EventTicket.Application.Features.Tickets.Queries.GetUserTickets;
using EventTicket.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// Registration, the participant's own ticket list, one ticket with its QR image, and
/// cancellation. Every action here acts on the caller's own tickets; nothing takes a user id
/// from the request.
/// </summary>
[Authorize(Roles = Roles.Participant)]
public sealed class TicketsController : ApiControllerBase
{
    /// <summary>
    /// Claims one seat per attendee and issues one ticket each, all or none. An absent or
    /// empty body claims a single, unattributed seat - what this endpoint did before attendee
    /// details existed.
    /// </summary>
    [HttpPost("events/{eventId:guid}/tickets")]
    [ProducesResponseType(typeof(IReadOnlyList<TicketDetailsDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyList<TicketDetailsDto>>> Register(
        Guid eventId, RegisterForEventRequest? request, CancellationToken cancellationToken)
    {
        var attendees = (request?.Attendees ?? [])
            .Select(attendee => new AttendeeDetails(
                attendee.FirstName,
                attendee.Surname,
                attendee.DateOfBirth,
                attendee.Gender,
                attendee.Nationality,
                attendee.IdNumber,
                attendee.ForSelf))
            .ToList();

        var tickets = await Sender.Send(new RegisterForEventCommand(eventId, attendees), cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = tickets[0].Id }, tickets);
    }

    /// <summary>Every ticket the caller holds, newest first.</summary>
    [HttpGet("tickets/mine")]
    [ProducesResponseType(typeof(IReadOnlyCollection<TicketListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<TicketListItemDto>>> GetMine(
        CancellationToken cancellationToken)
    {
        var tickets = await Sender.Send(new GetUserTicketsQuery(), cancellationToken);

        return Ok(tickets);
    }

    /// <summary>One ticket with its QR image.</summary>
    [HttpGet("tickets/{id:guid}")]
    [ProducesResponseType(typeof(TicketDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDetailsDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var ticket = await Sender.Send(new GetTicketDetailsQuery(id), cancellationToken);

        return Ok(ticket);
    }

    /// <summary>Gives the ticket back. The seat becomes available again immediately.</summary>
    [HttpPost("tickets/{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        await Sender.Send(new CancelTicketCommand(id), cancellationToken);

        return NoContent();
    }
}

/// <summary>The register request body. Every field is optional - an event's own required-field set (#77) decides what registration actually needs.</summary>
public sealed record RegisterForEventRequest(IReadOnlyList<AttendeeDetailsRequest>? Attendees);

/// <summary>One ticket's worth of attendee details, all optional at this layer - see <c>Ticket</c>'s own doc comment for why.</summary>
public sealed record AttendeeDetailsRequest(
    string? FirstName,
    string? Surname,
    DateOnly? DateOfBirth,
    Gender? Gender,
    Nationality? Nationality,
    string? IdNumber,

    /// <summary>
    /// "This attendee is me." The deferred fields the event asked for and this entry left
    /// blank are then taken from the caller's own profile (#155). Absent means false, so a
    /// caller that does not send it keeps exactly today's behaviour. At most one per request.
    /// </summary>
    bool ForSelf = false);
