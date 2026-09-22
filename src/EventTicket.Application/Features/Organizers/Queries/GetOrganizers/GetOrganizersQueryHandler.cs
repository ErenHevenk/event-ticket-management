using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Organizers.Dtos;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Organizers.Queries.GetOrganizers;

public sealed class GetOrganizersQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<GetOrganizersQuery, PagedResult<OrganizerListItemDto>>
{
    public async Task<PagedResult<OrganizerListItemDto>> Handle(
        GetOrganizersQuery request,
        CancellationToken cancellationToken)
    {
        currentUser.RequireUserId();

        if (currentUser.Role is not UserRole.Admin)
        {
            throw new ForbiddenAccessException("Only an Admin can see the organizer directory.");
        }

        var query = context.Users.AsNoTracking().Where(user => user.Role == UserRole.Organizer);

        if (request.IsApproved is { } isApproved)
        {
            query = query.Where(user => user.IsApproved == isApproved);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(user => user.IsApproved)
            .ThenByDescending(user => user.CreatedDate)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(user => new OrganizerListItemDto(
                user.Id,
                user.Name,
                user.OrganizationName,
                user.Email,
                user.Phone,
                user.CreatedDate,
                user.IsApproved))
            .ToListAsync(cancellationToken);

        return new PagedResult<OrganizerListItemDto>(items, request.Page, request.PageSize, totalCount);
    }
}
