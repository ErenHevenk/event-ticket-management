using EventTicket.API.Common;
using EventTicket.Application.Features.Favourites.Commands.AddFavourite;
using EventTicket.Application.Features.Favourites.Commands.RemoveFavourite;
using EventTicket.Application.Features.Favourites.Dtos;
using EventTicket.Application.Features.Favourites.Queries.GetMyFavourites;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// Marking, un-marking and listing the caller's own favourite events (#106). Every action acts
/// on the caller's own favourites; nothing takes a user id from the request.
/// </summary>
[Authorize(Roles = Roles.Participant)]
public sealed class FavouritesController : ApiControllerBase
{
    /// <summary>Marks an event as a favourite. Answers with the caller's whole favourites list.</summary>
    [HttpPost("events/{eventId:guid}/favourite")]
    [ProducesResponseType(typeof(IReadOnlyCollection<FavouriteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyCollection<FavouriteDto>>> Add(Guid eventId, CancellationToken cancellationToken)
    {
        var favourites = await Sender.Send(new AddFavouriteCommand(eventId), cancellationToken);

        return Ok(favourites);
    }

    /// <summary>Removes an event from the caller's favourites. Answers with the caller's whole favourites list.</summary>
    [HttpDelete("events/{eventId:guid}/favourite")]
    [ProducesResponseType(typeof(IReadOnlyCollection<FavouriteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyCollection<FavouriteDto>>> Remove(Guid eventId, CancellationToken cancellationToken)
    {
        var favourites = await Sender.Send(new RemoveFavouriteCommand(eventId), cancellationToken);

        return Ok(favourites);
    }

    /// <summary>Every event the caller has favourited, most recently favourited first.</summary>
    [HttpGet("favourites/mine")]
    [ProducesResponseType(typeof(IReadOnlyCollection<FavouriteDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyCollection<FavouriteDto>>> GetMine(
        CancellationToken cancellationToken)
    {
        var favourites = await Sender.Send(new GetMyFavouritesQuery(), cancellationToken);

        return Ok(favourites);
    }
}
