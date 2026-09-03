using EventTicket.API.Common;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Venues.Commands.CreateVenue;
using EventTicket.Application.Features.Venues.Commands.UpdateVenue;
using EventTicket.Application.Features.Venues.Dtos;
using EventTicket.Application.Features.Venues.Queries.GetVenueById;
using EventTicket.Application.Features.Venues.Queries.GetVenues;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// Venues are a base definition: an admin maintains them, everybody signed in may read
/// them, because the event form cannot offer a venue selector otherwise.
/// </summary>
[Authorize]
[Route("api/venues")]
public sealed class VenuesController : ApiControllerBase
{
    /// <summary>The venue list, alphabetical, searchable by name or address.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<VenueDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<VenueDto>>> GetAll(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(new GetVenuesQuery(search, page, pageSize), cancellationToken);

        return Ok(result);
    }

    /// <summary>One venue, with the capacity the event form checks against.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(VenueDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<VenueDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var venue = await Sender.Send(new GetVenueByIdQuery(id), cancellationToken);

        return Ok(venue);
    }

    /// <summary>Adds a venue. <b>Admin only.</b></summary>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(VenueDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<VenueDto>> Create(
        [FromBody] CreateVenueRequest request,
        CancellationToken cancellationToken)
    {
        var venue = await Sender.Send(
            new CreateVenueCommand(request.Name, request.Address, request.City, request.Capacity),
            cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = venue.Id }, venue);
    }

    /// <summary>
    /// Corrects a venue. <b>Admin only.</b> Answers 409 when the new capacity would be
    /// smaller than an event already standing there.
    /// </summary>
    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(VenueDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<VenueDto>> Update(
        Guid id,
        [FromBody] UpdateVenueRequest request,
        CancellationToken cancellationToken)
    {
        var venue = await Sender.Send(
            new UpdateVenueCommand(id, request.Name, request.Address, request.City, request.Capacity),
            cancellationToken);

        return Ok(venue);
    }
}

/// <summary>The create body.</summary>
public sealed record CreateVenueRequest(string Name, string Address, string City, int Capacity);

/// <summary>The update body. The venue comes from the route, so there is no id in here.</summary>
public sealed record UpdateVenueRequest(string Name, string Address, string City, int Capacity);
