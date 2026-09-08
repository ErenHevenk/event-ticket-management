using EventTicket.Application.Features.Cart.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Cart.Queries.GetMyCart;

/// <summary>The caller's own cart. Takes no user id; there is no way to read somebody else's.</summary>
public sealed record GetMyCartQuery : IRequest<CartDto>;
