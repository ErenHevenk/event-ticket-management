using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Favourites.Dtos;

/// <summary>
/// One favourited event, carrying enough of the event's own shape that My favourites needs no
/// second request per row - the same reasoning <c>EventListItemDto</c> already gives for
/// carrying venue and category names rather than only their ids.
/// </summary>
public sealed record FavouriteDto(
    Guid EventId,
    string EventTitle,
    string CategoryName,

    /// <summary>The category's machine key, or null if an Admin added it. See ADR-0208.</summary>
    string? CategorySlug,
    string VenueName,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    decimal Price,
    EventStatus Status,
    string? ImageUrl,
    DateTimeOffset CreatedDate);
