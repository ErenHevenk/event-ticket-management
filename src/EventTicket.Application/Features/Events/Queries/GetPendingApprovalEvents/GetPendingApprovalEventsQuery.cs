using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Queries.GetPendingApprovalEvents;

/// <summary>
/// The Admin queue: every event waiting for a decision, soonest first.
///
/// The detail shape rather than the list one, so an Admin can see who submitted it and
/// what they wrote without a second fetch before deciding.
/// </summary>
public sealed record GetPendingApprovalEventsQuery(
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<EventDetailDto>>;
