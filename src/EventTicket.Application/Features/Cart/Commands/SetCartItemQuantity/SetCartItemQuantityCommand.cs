using EventTicket.Application.Features.Cart.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Cart.Commands.SetCartItemQuantity;

/// <summary>
/// Sets a line's quantity to exactly this number, for a participant editing it directly.
///
/// <para>
/// Absolute, where <c>AddToCartCommand</c> is additive. Both exist because a stepper and an
/// "Add to cart" button mean different things, and making one do both is how a stepper set to
/// three ends up asking for six.
/// </para>
/// </summary>
public sealed record SetCartItemQuantityCommand(Guid EventId, int Quantity) : IRequest<CartDto>;
