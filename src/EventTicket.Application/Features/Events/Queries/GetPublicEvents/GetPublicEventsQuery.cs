using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
using MediatR;

namespace EventTicket.Application.Features.Events.Queries.GetPublicEvents;

/// <summary>
/// The participant-facing event list, soonest first. Drafts are excluded by the query
/// itself, which is what makes rule 1 a guarantee rather than an intention.
///
/// A cancelled event is still listed, and carries its status, because "is it still on?" is
/// a question a participant needs answered rather than hidden.
/// </summary>
/// <param name="Search">Matches the title, ignoring case.</param>
/// <param name="Status">Narrows to one status. Draft is refused by the validator.</param>
/// <param name="VenueId">One venue's schedule. The event form uses it to warn about a clash.</param>
/// <param name="City">The venue's city, matched exactly (case-insensitive).</param>
/// <param name="StartingFrom">Only events starting at or after this moment.</param>
/// <param name="StartingBefore">Only events starting before this moment.</param>
/// <param name="Timeframe">
/// Which side of now the event sits on, derived from its end date rather than its status
/// (ADR-0020 §7). Left out, both sides are listed, which is the behaviour that was here before.
/// </param>
public sealed record GetPublicEventsQuery(
    string? Search = null,
    Guid? CategoryId = null,
    Guid? VenueId = null,
    string? City = null,
    EventStatus? Status = null,
    DateTimeOffset? StartingFrom = null,
    DateTimeOffset? StartingBefore = null,
    EventTimeframe? Timeframe = null,

    /// <summary>
    /// Inclusive price bounds, in lira. A range rather than named bands - see the query
    /// handler for why. Either end may stand alone: <c>maxPrice=0</c> is "free events only",
    /// which is the one people will actually reach for.
    /// </summary>
    decimal? MinPrice = null,
    decimal? MaxPrice = null,

    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<EventListItemDto>>;
