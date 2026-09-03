using EventTicket.API.Common;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Commands.ChangeEventStatus;
using EventTicket.Application.Features.Events.Commands.CreateEvent;
using EventTicket.Application.Features.Events.Commands.PublishEvent;
using EventTicket.Application.Features.Events.Commands.UpdateEvent;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Application.Features.Events.Queries.GetEventById;
using EventTicket.Application.Features.Events.Queries.GetOrganizerEvents;
using EventTicket.Application.Features.Events.Queries.GetOrganizerReport;
using EventTicket.Application.Features.Events.Queries.GetPublicEvents;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// Events. Reading the list is open to anybody signed in; creating and running one belongs
/// to its organizer, and to an admin.
/// </summary>
[Authorize]
[Route("api/events")]
public sealed class EventsController : ApiControllerBase
{
    /// <summary>The participant-facing list, soonest first. Drafts are never in it.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<EventListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<EventListItemDto>>> GetAll(
        [FromQuery] string? search = null,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] Guid? venueId = null,
        [FromQuery] EventStatus? status = null,
        [FromQuery] DateTimeOffset? startingFrom = null,
        [FromQuery] DateTimeOffset? startingBefore = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new GetPublicEventsQuery(
                search, categoryId, venueId, status, startingFrom, startingBefore, page, pageSize),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// The events the caller runs, drafts included, newest first. An admin gets all of them.
    /// </summary>
    [HttpGet("mine")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(PagedResult<EventListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<EventListItemDto>>> GetMine(
        [FromQuery] string? search = null,
        [FromQuery] EventStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new GetOrganizerEventsQuery(search, status, page, pageSize), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// The same events as <see cref="GetMine"/>, with what each one filled, admitted and
    /// scored, and the totals underneath them. Organizer or Admin.
    ///
    /// The totals cover every event the filters matched, not only the page returned - see
    /// ADR-0205.
    /// </summary>
    [HttpGet("reports")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(OrganizerReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<OrganizerReportDto>> GetReport(
        [FromQuery] string? search = null,
        [FromQuery] EventStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new GetOrganizerReportQuery(search, status, page, pageSize), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// One event. A draft answers 404 to anybody but its organizer and an admin, so that a
    /// status code cannot be used to discover that a draft exists.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await Sender.Send(new GetEventByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Creates an event as a draft. Organizer or Admin. The organizer is taken from the
    /// token, so there is no organizer id in the body.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EventDetailDto>> Create(
        [FromBody] CreateEventRequest request,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(
            new CreateEventCommand(
                request.VenueId,
                request.CategoryId,
                request.Title,
                request.Description,
                request.ImageUrl,
                request.StartDate,
                request.EndDate,
                request.RegistrationStartDate,
                request.RegistrationEndDate,
                request.Capacity),
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    /// <summary>
    /// Rewrites an event's details. Its organizer, or an Admin. The status is not changed
    /// here; the four actions below do that.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EventDetailDto>> Update(
        Guid id,
        [FromBody] UpdateEventRequest request,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(
            new UpdateEventCommand(
                id,
                request.VenueId,
                request.CategoryId,
                request.Title,
                request.Description,
                request.ImageUrl,
                request.StartDate,
                request.EndDate,
                request.RegistrationStartDate,
                request.RegistrationEndDate,
                request.Capacity),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>Makes a draft public and claims its venue. Its organizer, or an Admin.</summary>
    [HttpPost("{id:guid}/publish")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ActionResult<EventDetailDto>> Publish(Guid id, CancellationToken cancellationToken) =>
        SendStatusChange(new PublishEventCommand(id), cancellationToken);

    /// <summary>Stops new registrations without ending the event.</summary>
    [HttpPost("{id:guid}/close-registration")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ActionResult<EventDetailDto>> CloseRegistration(Guid id, CancellationToken cancellationToken) =>
        SendStatusChange(new ChangeEventStatusCommand(id, EventStatus.RegistrationClosed), cancellationToken);

    /// <summary>Marks the event as having happened. Feedback becomes possible from here.</summary>
    [HttpPost("{id:guid}/complete")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ActionResult<EventDetailDto>> Complete(Guid id, CancellationToken cancellationToken) =>
        SendStatusChange(new ChangeEventStatusCommand(id, EventStatus.Completed), cancellationToken);

    /// <summary>Calls the event off and gives its venue back.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ActionResult<EventDetailDto>> Cancel(Guid id, CancellationToken cancellationToken) =>
        SendStatusChange(new ChangeEventStatusCommand(id, EventStatus.Cancelled), cancellationToken);

    /// <summary>The four lifecycle actions differ only in the command they send.</summary>
    private async Task<ActionResult<EventDetailDto>> SendStatusChange(
        IRequest<EventDetailDto> command,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(command, cancellationToken);

        return Ok(result);
    }
}

/// <summary>The create body. The organizer comes from the token and the status is always Draft.</summary>
public sealed record CreateEventRequest(
    Guid VenueId,
    Guid CategoryId,
    string Title,
    string? Description,
    string? ImageUrl,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity);

/// <summary>The update body. The event comes from the route, so there is no id in here.</summary>
public sealed record UpdateEventRequest(
    Guid VenueId,
    Guid CategoryId,
    string Title,
    string? Description,
    string? ImageUrl,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity);
