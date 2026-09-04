using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Queries.GetPendingApprovalEvents;

public sealed class GetPendingApprovalEventsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<GetPendingApprovalEventsQuery, PagedResult<EventDetailDto>>
{
    public async Task<PagedResult<EventDetailDto>> Handle(
        GetPendingApprovalEventsQuery request,
        CancellationToken cancellationToken)
    {
        currentUser.RequireUserId();

        if (currentUser.Role is not UserRole.Admin)
        {
            throw new ForbiddenAccessException("Only an Admin can see the approval queue.");
        }

        var query = context.Events
            .AsNoTracking()
            .Where(e => e.Status == EventStatus.PendingApproval);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(e => e.StartDate)
            .ThenBy(e => e.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(EventProjections.ToDetail)
            .ToListAsync(cancellationToken);

        return new PagedResult<EventDetailDto>(items, request.Page, request.PageSize, totalCount);
    }
}
