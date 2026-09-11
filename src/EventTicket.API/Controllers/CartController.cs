using EventTicket.API.Common;
using EventTicket.Application.Features.Cart.Commands.AddToCart;
using EventTicket.Application.Features.Cart.Commands.RemoveFromCart;
using EventTicket.Application.Features.Cart.Commands.SetCartItemQuantity;
using EventTicket.Application.Features.Cart.Dtos;
using EventTicket.Application.Features.Cart.Queries.GetMyCart;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EventTicket.API.Controllers;

/// <summary>
/// The caller's own cart. Every action acts on the caller's cart; nothing takes a user id from
/// the request, so there is no shape of call that reads or edits somebody else's.
///
/// <para>
/// Every action returns the whole cart rather than the line it touched - a client that has to
/// reassemble the cart from a single line gets it wrong the first time two tabs are open.
/// </para>
/// </summary>
[Authorize(Roles = Roles.Participant)]
[Route("api/cart")]
public sealed class CartController : ApiControllerBase
{
    /// <summary>Everything in the caller's cart, most recently touched first.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CartDto>> GetMine(CancellationToken cancellationToken) =>
        Ok(await Sender.Send(new GetMyCartQuery(), cancellationToken));

    /// <summary>Adds an event, or increases the line already there.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimiterPolicies.Cart)]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CartDto>> Add(
        [FromBody] AddToCartRequest request,
        CancellationToken cancellationToken) =>
        Ok(await Sender.Send(new AddToCartCommand(request.EventId, request.Quantity), cancellationToken));

    /// <summary>Sets a line's quantity to exactly this number.</summary>
    [HttpPut("{eventId:guid}")]
    [EnableRateLimiting(RateLimiterPolicies.Cart)]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CartDto>> SetQuantity(
        Guid eventId,
        [FromBody] SetQuantityRequest request,
        CancellationToken cancellationToken) =>
        Ok(await Sender.Send(new SetCartItemQuantityCommand(eventId, request.Quantity), cancellationToken));

    /// <summary>Takes one event out of the cart.</summary>
    [HttpDelete("{eventId:guid}")]
    [EnableRateLimiting(RateLimiterPolicies.Cart)]
    [ProducesResponseType(typeof(CartDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CartDto>> Remove(Guid eventId, CancellationToken cancellationToken) =>
        Ok(await Sender.Send(new RemoveFromCartCommand(eventId), cancellationToken));

    /// <summary>The body of an add. A request record rather than the command itself, the same
    /// way <c>CreateEventRequest</c> is - a command is free to carry things the caller must not
    /// be able to set, and binding it straight off the wire is how one of them eventually does.</summary>
    public sealed record AddToCartRequest(Guid EventId, int Quantity);

    /// <summary>The quantity, with the event taken from the route rather than the body.</summary>
    public sealed record SetQuantityRequest(int Quantity);
}
