using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Queries.GetTrendingEvents;

public sealed class GetTrendingEventsQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<GetTrendingEventsQuery, IReadOnlyList<TrendingEventDto>>
{
    public async Task<IReadOnlyList<TrendingEventDto>> Handle(
        GetTrendingEventsQuery request, CancellationToken cancellationToken)
    {
        var take = Math.Clamp(request.Take, 1, 50);

        // Excluded rather than shown again: the point of this list is what OTHER
        // participants like, not a second copy of the one the caller's own favourites screen
        // already shows them. Empty, not skipped, for a signed-out caller - the endpoint is
        // AllowAnonymous, and nothing needs excluding when there is no caller to exclude for.
        var ownFavouriteEventIds = currentUser.UserId is { } userId
            ? await context.Favourites
                .Where(favourite => favourite.UserId == userId)
                .Select(favourite => favourite.EventId)
                .ToListAsync(cancellationToken)
            : [];

        // Counted and ranked first, on the favourites table alone - only a published event's
        // row can win a customer, so unpublished ones are excluded here rather than filtered
        // out of a shorter list afterwards, which could hand back fewer than `take` even when
        // enough published events actually qualify.
        // `ThenBy(EventId)` breaks ties: nothing else here orders equally-favourited events
        // consistently, and early on (few favourites cast) most rows tie - without a second
        // key, both which events appear and their order at the `take` cut-off are whatever the
        // query plan happens to produce, not something a re-run repeats.
        var ranked = await context.Favourites
            .Where(favourite => favourite.Event!.Status == EventStatus.Published
                && !ownFavouriteEventIds.Contains(favourite.EventId))
            .GroupBy(favourite => favourite.EventId)
            .Select(group => new { EventId = group.Key, Count = group.Count() })
            .OrderByDescending(group => group.Count)
            .ThenBy(group => group.EventId)
            .Take(take)
            .ToListAsync(cancellationToken);

        var rankedEventIds = ranked.Select(group => group.EventId).ToList();

        // The event shape is a second query rather than one join, so the GroupBy above stays
        // on the favourites table alone - EF's SQL for a GroupBy-then-join is markedly worse
        // than two simple queries here, and the row count on each side is small (`take` at
        // most).
        var events = await context.Events
            .AsNoTracking()
            .Where(e => rankedEventIds.Contains(e.Id))
            .Select(e => new
            {
                e.Id,
                e.Title,
                CategoryName = e.Category!.Name,
                CategorySlug = e.Category.Slug,
                VenueName = e.Venue!.Name,
                VenueCity = e.Venue.City,
                e.StartDate,
                e.Price,
                e.CoverImageUrl,
            })
            .ToDictionaryAsync(e => e.Id, cancellationToken);

        // Built from `ranked`, not from `events`, so the favourite-count order survives -
        // a dictionary keyed by id carries no order of its own.
        return ranked
            .Where(group => events.ContainsKey(group.EventId))
            .Select(group =>
            {
                var e = events[group.EventId];
                return new TrendingEventDto(
                    e.Id, e.Title, e.CategoryName, e.CategorySlug, e.VenueName, e.VenueCity,
                    e.StartDate, e.Price, e.CoverImageUrl, group.Count);
            })
            .ToList();
    }
}
