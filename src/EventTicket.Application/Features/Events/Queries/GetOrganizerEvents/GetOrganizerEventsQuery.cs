using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;

namespace EventTicket.Application.Features.Events.Queries.GetOrganizerEvents;

/// <summary>
/// The organizer's own events, drafts included, newest first - the "my events" grid.
///
/// The organizer is taken from the token rather than from a parameter, so there is no id to
/// tamper with. An admin sees every event, which is what rule 11 says about admins.
/// </summary>
public sealed record GetOrganizerEventsQuery(
    string? Search = null,
    EventStatus? Status = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<EventListItemDto>>;
