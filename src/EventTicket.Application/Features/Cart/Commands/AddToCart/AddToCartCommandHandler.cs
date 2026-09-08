using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Cart.Dtos;
using EventTicket.Application.Features.Cart.Queries.GetMyCart;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Cart.Commands.AddToCart;

public sealed class AddToCartCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<AddToCartCommand, CartDto>
{
    public async Task<CartDto> Handle(AddToCartCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.EventId, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.EventId);

        // Checked here so a participant is told now rather than at checkout, and checked again
        // at checkout because this answer goes stale the moment it is given - the window can
        // close while the cart sits there. ADR-0020 §4: the cart decides, the checkout
        // guarantees.
        if (!EventRules.IsRegistrationOpen(@event, clock.UtcNow))
        {
            throw new ConflictException("Registration is not open for this event.");
        }

        var existing = await context.CartItems
            .SingleOrDefaultAsync(
                item => item.UserId == userId && item.EventId == request.EventId,
                cancellationToken);

        if (existing is null)
        {
            context.CartItems.Add(new CartItem
            {
                UserId = userId,
                EventId = request.EventId,
                Quantity = request.Quantity,
                UpdatedDate = clock.UtcNow
            });
        }
        else
        {
            var combined = CartRules.CombinedQuantity(existing.Quantity, request.Quantity);

            // Refused rather than clamped. A cart that quietly holds ten when eleven were asked
            // for has told the participant something untrue about their own order, and they
            // find out at the till.
            if (!CartRules.IsQuantityInRange(combined))
            {
                throw new ConflictException(
                    $"A cart line holds at most {CartRules.MaxQuantityPerLine} tickets, and this "
                    + $"one already holds {existing.Quantity}.");
            }

            existing.Quantity = combined;
            existing.UpdatedDate = clock.UtcNow;
        }

        await context.SaveChangesAsync(cancellationToken);

        return await CartReader.ReadAsync(context, userId, cancellationToken);
    }
}
