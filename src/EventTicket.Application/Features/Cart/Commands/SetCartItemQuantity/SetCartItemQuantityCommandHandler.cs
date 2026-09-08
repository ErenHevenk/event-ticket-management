using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Cart.Dtos;
using EventTicket.Application.Features.Cart.Queries.GetMyCart;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Cart.Commands.SetCartItemQuantity;

public sealed class SetCartItemQuantityCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<SetCartItemQuantityCommand, CartDto>
{
    public async Task<CartDto> Handle(SetCartItemQuantityCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var item = await context.CartItems
            .SingleOrDefaultAsync(
                line => line.UserId == userId && line.EventId == request.EventId,
                cancellationToken)
            ?? throw new NotFoundException(nameof(CartItem), request.EventId);

        // Registration is not re-checked here on purpose. Lowering a quantity, or leaving it
        // where it is, must keep working on a line whose window has closed - otherwise the only
        // way out of a stale line is to remove it, and a participant who wants two of the five
        // is told to start again. Whether the line can be *bought* is checkout's question, and
        // it asks it under the lock.
        item.Quantity = request.Quantity;
        item.UpdatedDate = clock.UtcNow;

        await context.SaveChangesAsync(cancellationToken);

        return await CartReader.ReadAsync(context, userId, cancellationToken);
    }
}
