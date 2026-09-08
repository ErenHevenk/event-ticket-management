using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Cart.Dtos;
using EventTicket.Application.Features.Cart.Queries.GetMyCart;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Cart.Commands.RemoveFromCart;

public sealed class RemoveFromCartCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<RemoveFromCartCommand, CartDto>
{
    public async Task<CartDto> Handle(RemoveFromCartCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var item = await context.CartItems
            .SingleOrDefaultAsync(
                line => line.UserId == userId && line.EventId == request.EventId,
                cancellationToken)
            ?? throw new NotFoundException(nameof(CartItem), request.EventId);

        context.CartItems.Remove(item);
        await context.SaveChangesAsync(cancellationToken);

        return await CartReader.ReadAsync(context, userId, cancellationToken);
    }
}
