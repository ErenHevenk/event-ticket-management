using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Queries.GetPublicEvents;

public sealed class GetPublicEventsQueryHandler(IApplicationDbContext context, IDateTimeProvider clock)
    : IRequestHandler<GetPublicEventsQuery, PagedResult<EventListItemDto>>
{
    public async Task<PagedResult<EventListItemDto>> Handle(
        GetPublicEventsQuery request,
        CancellationToken cancellationToken)
    {
        // Rule 1, and the cancelled-event hide, guaranteed here rather than trusted to every
        // caller. This line is the reason an event nobody has approved, or one that has been
        // called off, cannot leak into a participant's list, so it is the first one.
        //
        // It says what EventRules.IsVisibleToParticipants says, spelled out because a predicate
        // cannot be translated to SQL - the same shape, and the same drift risk, as
        // VenueAvailability.FindConflictAsync against HoldsTheVenue. A handler test pins them
        // together: it walks every status and fails if this list and that rule disagree.
        var query = context.Events
            .AsNoTracking()
            .Where(e => e.Status != EventStatus.Draft
                && e.Status != EventStatus.PendingApproval
                && e.Status != EventStatus.Cancelled);

        if (request.Status is { } status)
        {
            query = query.Where(e => e.Status == status);
        }

        if (request.CategoryId is { } categoryId)
        {
            query = query.Where(e => e.CategoryId == categoryId);
        }

        // One venue's schedule. The event form asks for it, together with a date range, to
        // warn about a clash while the organizer is still typing rather than at save time.
        if (request.VenueId is { } venueId)
        {
            query = query.Where(e => e.VenueId == venueId);
        }

        if (!string.IsNullOrWhiteSpace(request.City))
        {
            // Since ADR-0210 the column holds one of 81 canonical names, so this compares
            // against that name rather than folding both sides. The caller may still send any
            // spelling - 'istanbul', 'ISTANBUL', 'Istanbul' - and CanonicalName resolves it
            // here, which is what keeps the links and bookmarks written against #97's
            // documented `city=Istanbul` working.
            //
            // The old form lower()'d the column in SQL and the term with ToLowerInvariant, and
            // could not survive this: ToLowerInvariant turns 'İstanbul' into an i followed by a
            // combining dot, which PostgreSQL's lower() does not produce. The validator has
            // already refused anything that names no province, so this is never null.
            var city = TurkiyeProvinces.CanonicalName(request.City);
            query = query.Where(e => e.Venue!.City == city);
        }

        if (request.StartingFrom is { } from)
        {
            query = query.Where(e => e.StartDate >= from);
        }

        if (request.StartingBefore is { } before)
        {
            query = query.Where(e => e.StartDate < before);
        }

        // Past and upcoming, split by the end date rather than by the status (ADR-0020 §7).
        // Status is a different question: Completed is set by a transition that can lag, so
        // an event that ended an hour ago belongs in the past whatever its row currently
        // reads. Both filters may be given at once and they simply AND. Cancelled is already
        // gone from this query, so it is not a third axis here.
        //
        // The boundary is half-open, the same convention as venue occupancy (ADR-0202): an
        // event runs over [StartDate, EndDate), so at exactly EndDate it is already past.
        // This repeats EventRules.HasEnded because a predicate cannot be translated to SQL -
        // the same shape, and the same drift risk, as the rule 1 line at the top. A handler
        // test pins the two together.
        if (request.Timeframe is { } timeframe)
        {
            var now = clock.UtcNow;

            query = timeframe is EventTimeframe.Past
                ? query.Where(e => e.EndDate <= now)
                : query.Where(e => e.EndDate > now);
        }

        // Inclusive at both ends, and either may stand alone.
        //
        // A range rather than named bands, which #107 left open. Bands read better in a panel,
        // but their thresholds have to be chosen before there is any spread of real prices to
        // choose them from - and a band that turns out to be wrong is worse than a plain range,
        // because it looks like somebody decided it. A range is honest about a long tail and
        // costs nothing to replace with bands later, since bands are a range with the numbers
        // filled in by the caller rather than a different query.
        //
        // maxPrice=0 is the case that matters most: it means "free events only", and it works
        // because free is a price of zero rather than a separate concept (ADR-0020 section 3).
        if (request.MinPrice is { } minPrice)
        {
            query = query.Where(e => e.Price >= minPrice);
        }

        if (request.MaxPrice is { } maxPrice)
        {
            query = query.Where(e => e.Price <= maxPrice);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // ADR-0200: the term is folded in .NET so it must be culture-free; the column is
            // folded by PostgreSQL, which has no culture and no ToLowerInvariant.
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(e => e.Title.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(e => e.StartDate)
            .ThenBy(e => e.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(EventProjections.ToListItem)
            .ToListAsync(cancellationToken);

        return new PagedResult<EventListItemDto>(items, request.Page, request.PageSize, totalCount);
    }
}
