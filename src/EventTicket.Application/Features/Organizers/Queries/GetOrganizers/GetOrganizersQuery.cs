using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Organizers.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Organizers.Queries.GetOrganizers;

/// <summary>The Admin's organizer directory. Omitting <see cref="IsApproved"/> returns everybody.</summary>
public sealed record GetOrganizersQuery(
    bool? IsApproved,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<OrganizerListItemDto>>;
