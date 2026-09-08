using EventTicket.Application.Features.Cart.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Cart.Commands.RemoveFromCart;

/// <summary>Takes one event out of the caller's cart entirely.</summary>
public sealed record RemoveFromCartCommand(Guid EventId) : IRequest<CartDto>;
