using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Cart.Dtos;
using EventTicket.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Cart.Queries.GetMyCart;

/// <summary>
/// The one place a cart is turned into a <see cref="CartDto"/>.
///
/// <para>
/// Shared by the query and by every command, because a command that changes the cart returns
/// the whole cart rather than the line it touched: a quantity stepper that has to guess what
/// the rest of the cart now looks like guesses wrong the first time two tabs are open. One
/// projection also means the shape cannot drift between "the cart you read" and "the cart you
/// get back after changing it".
/// </para>
///
/// <para>
/// The money is multiplied out here, in the projection, so it is the database that does the
/// arithmetic on the row it already holds and there is no window in which a price is read and
/// then multiplied against a quantity that has since changed.
/// </para>
/// </summary>
internal static class CartReader
{
    public static async Task<CartDto> ReadAsync(
        IApplicationDbContext context,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var lines = await context.CartItems
            .AsNoTracking()
            // A cancelled event is off the product. The cart row may still exist; this read
            // pretends it does not, so the participant is not shown a Cancelled badge.
            .Where(item => item.UserId == userId && item.Event!.Status != EventStatus.Cancelled)
            .OrderByDescending(item => item.UpdatedDate)
            .Select(item => new CartLineDto(
                item.EventId,
                item.Event!.Title,
                item.Event.Category!.Name,
                item.Event.Category.Slug,
                item.Event.Venue!.Name,
                item.Event.Venue.City,
                item.Event.StartDate,
                item.Event.EndDate,
                item.Event.Status.ToString(),
                item.Quantity,
                item.Event.Price,
                item.Event.Price * item.Quantity,
                // Ordered in the subquery for the same reason EventProjections orders its own
                // copy: the same line should answer with the same list every time. Checkout
                // draws one field per entry, so an order that wandered between two calls would
                // reshuffle a form somebody was halfway through filling in.
                item.Event.RequiredFields
                    .OrderBy(required => required.Field)
                    .Select(required => required.Field)
                    .ToList(),
                item.UpdatedDate))
            .ToListAsync(cancellationToken);

        return new CartDto(
            lines,
            lines.Sum(line => line.Quantity),
            lines.Sum(line => line.LineTotal));
    }
}
