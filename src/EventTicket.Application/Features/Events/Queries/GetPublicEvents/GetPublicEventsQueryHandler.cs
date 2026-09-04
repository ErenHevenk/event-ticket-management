using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Queries.GetPublicEvents;

public sealed class GetPublicEventsQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetPublicEventsQuery, PagedResult<EventListItemDto>>
{
    public async Task<PagedResult<EventListItemDto>> Handle(
        GetPublicEventsQuery request,
        CancellationToken cancellationToken)
    {
        // Rule 1, guaranteed here rather than trusted to every caller. This line is the
        // reason an event nobody has approved cannot leak into a participant's list, so it is
        // the first one.
        //
        // It says what EventRules.IsVisibleToParticipants says, spelled out because a predicate
        // cannot be translated to SQL - the same shape, and the same drift risk, as
        // VenueAvailability.FindConflictAsync against HoldsTheVenue. A handler test pins them
        // together: it walks every status and fails if this list and that rule disagree.
        var query = context.Events
            .AsNoTracking()
            .Where(e => e.Status != EventStatus.Draft && e.Status != EventStatus.PendingApproval);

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
            var city = request.City.Trim().ToLowerInvariant();
            query = query.Where(e => e.Venue!.City.ToLower() == city);
        }

        if (request.StartingFrom is { } from)
        {
            query = query.Where(e => e.StartDate >= from);
        }

        if (request.StartingBefore is { } before)
        {
            query = query.Where(e => e.StartDate < before);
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
