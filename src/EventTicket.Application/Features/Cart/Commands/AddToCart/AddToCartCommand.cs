using EventTicket.Application.Features.Cart.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Cart.Commands.AddToCart;

/// <summary>
/// Puts an event in the caller's cart, or increases the line that is already there.
///
/// <para>
/// Additive rather than absolute, because that is what pressing "Add to cart" twice means. Use
/// <c>SetCartItemQuantityCommand</c> when the participant is editing a number directly - the two
/// look similar and behave differently, and using the wrong one is how a quantity stepper ends
/// up doubling.
/// </para>
/// </summary>
public sealed record AddToCartCommand(Guid EventId, int Quantity) : IRequest<CartDto>;
