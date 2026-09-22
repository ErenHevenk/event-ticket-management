using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Queries.GetOrganizerEvents;

public sealed class GetOrganizerEventsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<GetOrganizerEventsQuery, PagedResult<EventListItemDto>>
{
    public async Task<PagedResult<EventListItemDto>> Handle(
        GetOrganizerEventsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        // ADR-0511. Cancelled events never appear in the organizer grid, even when the
        // caller asks for that status — a called-off row has no screen left to land on.
        var query = context.Events.AsNoTracking()
            .Where(e => e.Status != EventStatus.Cancelled);

        // Rule 11: an organizer sees their own, an admin sees all of them.
        if (currentUser.Role is not UserRole.Admin)
        {
            query = query.Where(e => e.OrganizerId == userId);
        }

        if (request.Status is { } status)
        {
            query = query.Where(e => e.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // ADR-0200.
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(e => e.Title.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(e => e.CreatedDate)
            .ThenBy(e => e.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(EventProjections.ToListItem)
            .ToListAsync(cancellationToken);

        return new PagedResult<EventListItemDto>(items, request.Page, request.PageSize, totalCount);
    }
}
