using EventTicket.API.Common;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Cities.Dtos;
using EventTicket.Application.Features.Events.Commands.ApproveEvent;
using EventTicket.Application.Features.Events.Commands.ChangeEventStatus;
using EventTicket.Application.Features.Events.Commands.CreateEvent;
using EventTicket.Application.Features.Events.Commands.RejectEvent;
using EventTicket.Application.Features.Events.Commands.SubmitForApproval;
using EventTicket.Application.Features.Events.Commands.UpdateEvent;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Application.Features.Events.Queries.GetEventById;
using EventTicket.Application.Features.Events.Queries.GetEventCities;
using EventTicket.Application.Features.Events.Queries.GetOrganizerEvents;
using EventTicket.Application.Features.Events.Queries.GetPendingApprovalEvents;
using EventTicket.Application.Features.Events.Queries.GetPublicEvents;
using EventTicket.Application.Features.Events.Queries.GetTrendingEvents;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// Events. The participant-facing list and one event's detail are open to anybody at all,
/// signed in or not - a catalogue nobody can read until they have an account is a shop with
/// the shutters down. Creating and running an event belongs to its organizer, and to an admin.
///
/// The class stays [Authorize] and the two public reads opt out individually, so a new action
/// added here is closed until somebody decides otherwise.
/// </summary>
[Authorize]
[Route("api/events")]
public sealed class EventsController : ApiControllerBase
{
    /// <summary>
    /// The participant-facing list, soonest first. Open to anonymous callers. Drafts are
    /// never in it - the query filters them out in SQL rather than trusting the caller.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PagedResult<EventListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<EventListItemDto>>> GetAll(
        [FromQuery] string? search = null,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] Guid? venueId = null,
        [FromQuery] string? city = null,
        [FromQuery] EventStatus? status = null,
        [FromQuery] DateTimeOffset? startingFrom = null,
        [FromQuery] DateTimeOffset? startingBefore = null,
        [FromQuery] EventTimeframe? timeframe = null,
        [FromQuery] decimal? minPrice = null,
        [FromQuery] decimal? maxPrice = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new GetPublicEventsQuery(
                search, categoryId, venueId, city, status, startingFrom, startingBefore,
                timeframe, minPrice, maxPrice, page, pageSize),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// The provinces something is on in, in plate-code order. Open to anonymous callers.
    ///
    /// What the events list's city filter offers. Deliberately not the venue list: that is the
    /// admin's catalogue, it contains rooms nothing is booked in, and it needs an account -
    /// three reasons it answers a different question from the one the filter asks.
    ///
    /// A draft's city is not in here. The filter would otherwise say somebody is running
    /// something in a province where the only event is one nobody has approved (rule 1).
    /// </summary>
    [HttpGet("cities")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<CityDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CityDto>>> GetCities(
        CancellationToken cancellationToken)
    {
        var cities = await Sender.Send(new GetEventCitiesQuery(), cancellationToken);

        return Ok(cities);
    }

    /// <summary>
    /// The most-favourited published events, most first. Open to anonymous callers, the same
    /// public-catalogue reasoning as <see cref="GetAll"/>.
    ///
    /// A signed-in caller's own favourites are excluded - the point of this list is what OTHER
    /// participants like, not a second copy of the caller's own favourites screen.
    /// </summary>
    [HttpGet("trending")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<TrendingEventDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TrendingEventDto>>> GetTrending(
        [FromQuery] int take = 12,
        CancellationToken cancellationToken = default)
    {
        var trending = await Sender.Send(new GetTrendingEventsQuery(take), cancellationToken);

        return Ok(trending);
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
    /// Events waiting for a decision, soonest first. Admin only. The detail shape, so the
    /// queue can show who submitted and what they wrote without a second fetch.
    /// </summary>
    [HttpGet("pending-approval")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(PagedResult<EventDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<EventDetailDto>>> GetPendingApproval(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new GetPendingApprovalEventsQuery(page, pageSize), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// One event. Open to anonymous callers.
    ///
    /// A draft answers 404 to anybody but its organizer and an admin - <b>including a caller
    /// with no token</b>, who gets the same 404 rather than the 401 a missing token would
    /// otherwise produce. Either code alone is fine; the two differing is what would let a
    /// stranger discover that a draft exists by reading the status.
    /// </summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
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
                request.CoverImageUrl,
                request.PosterImageUrl,
                request.StartDate,
                request.EndDate,
                request.RegistrationStartDate,
                request.RegistrationEndDate,
                request.Capacity,
                request.Price,
                request.RequiredAttendeeFields),
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    /// <summary>
    /// Rewrites an event's details. Its organizer, or an Admin. The status is not changed
    /// here; the lifecycle actions below do that.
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
                request.CoverImageUrl,
                request.PosterImageUrl,
                request.StartDate,
                request.EndDate,
                request.RegistrationStartDate,
                request.RegistrationEndDate,
                request.Capacity,
                request.Price,
                request.RequiredAttendeeFields),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Puts a draft in front of an Admin, and claims its venue. Its organizer, or an Admin.
    ///
    /// This is not publishing: an event becomes public only when an Admin approves it
    /// (ADR-0016). It is, however, the moment the room is taken - so a clash is refused here,
    /// to the organizer who can still move the event, rather than later to an Admin who
    /// cannot (ADR-0206).
    /// </summary>
    [HttpPost("{id:guid}/submit-for-approval")]
    [Authorize(Roles = Roles.OrganizerOrAdmin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ActionResult<EventDetailDto>> SubmitForApproval(Guid id, CancellationToken cancellationToken) =>
        SendStatusChange(new SubmitForApprovalCommand(id), cancellationToken);

    /// <summary>
    /// Lets a submitted event through. Admin only. The room was claimed at submit, so this
    /// does not take a venue code and does not re-check occupancy (ADR-0206).
    /// </summary>
    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ActionResult<EventDetailDto>> Approve(Guid id, CancellationToken cancellationToken) =>
        SendStatusChange(new ApproveEventCommand(id), cancellationToken);

    /// <summary>
    /// Sends a submitted event back to Draft with a reason the organizer can act on.
    /// Admin only. A rejection with no reason is a dead end (ADR-0016).
    /// </summary>
    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(EventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ActionResult<EventDetailDto>> Reject(
        Guid id,
        [FromBody] RejectEventRequest request,
        CancellationToken cancellationToken) =>
        SendStatusChange(new RejectEventCommand(id, request.Reason ?? ""), cancellationToken);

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

    /// <summary>The lifecycle actions differ only in the command they send.</summary>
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
    /// <summary>The wide banner across the top of the event page. Required (ADR-0212).</summary>
    string CoverImageUrl,

    /// <summary>The portrait artwork beside the description. Required (ADR-0212).</summary>
    string PosterImageUrl,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity,

    /// <summary>What one ticket costs, in lira. Zero means free (ADR-0020 §3).</summary>
    decimal Price,

    /// <summary>
    /// The attendee details registration must collect. Absent or empty means the two names
    /// only - they are always collected, and are added to whatever is sent.
    /// </summary>
    IReadOnlyList<AttendeeField>? RequiredAttendeeFields);

/// <summary>The update body. The event comes from the route, so there is no id in here.</summary>
public sealed record UpdateEventRequest(
    Guid VenueId,
    Guid CategoryId,
    string Title,
    string? Description,
    /// <summary>The wide banner across the top of the event page. Required (ADR-0212).</summary>
    string CoverImageUrl,

    /// <summary>The portrait artwork beside the description. Required (ADR-0212).</summary>
    string PosterImageUrl,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity,

    /// <summary>What one ticket costs, in lira. Zero means free (ADR-0020 §3).</summary>
    decimal Price,

    /// <summary>
    /// The attendee details registration must collect. Absent or empty means the two names
    /// only - they are always collected, and are added to whatever is sent.
    /// </summary>
    IReadOnlyList<AttendeeField>? RequiredAttendeeFields);

/// <summary>Why the submission is coming back. Required, and at most 500 characters.</summary>
public sealed record RejectEventRequest(string Reason);
