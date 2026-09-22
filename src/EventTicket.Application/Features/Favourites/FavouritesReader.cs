using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Favourites.Dtos;
using EventTicket.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Favourites;

/// <summary>
/// The one place a participant's favourites become <see cref="FavouriteDto"/>s.
///
/// Shared by the query and by both commands, the same reason <c>CartReader</c> is shared by
/// the cart's: a command that changes the list answers with the whole list rather than the
/// event it touched, so a screen holding it can simply replace what it has, and the shape
/// cannot drift between "the list you read" and "the list you get back after changing it".
/// </summary>
internal static class FavouritesReader
{
    public static async Task<IReadOnlyCollection<FavouriteDto>> ReadAsync(
        IApplicationDbContext context,
        Guid userId,
        CancellationToken cancellationToken) =>
        await context.Favourites
            .AsNoTracking()
            .Where(favourite => favourite.UserId == userId
                && favourite.Event!.Status != EventStatus.Cancelled)
            .OrderByDescending(favourite => favourite.CreatedDate)
            .Select(favourite => new FavouriteDto(
                favourite.EventId,
                favourite.Event!.Title,
                favourite.Event.Category!.Name,
                favourite.Event.Category.Slug,
                favourite.Event.Venue!.Name,
                favourite.Event.StartDate,
                favourite.Event.EndDate,
                favourite.Event.Price,
                favourite.Event.Status,
                // A favourite is a card, so it gets the cover (ADR-0212). The field keeps the
                // name it has: the DTO is Intern 3's and renaming their wire contract is
                // their call, not a side effect of this rename.
                favourite.Event.CoverImageUrl,
                favourite.CreatedDate))
            .ToListAsync(cancellationToken);
}
