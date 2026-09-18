namespace EventTicket.Application.Features.Events.Dtos;

/// <summary>
/// One row of the "most favourited" list - enough of the event's own shape that a carousel
/// card needs no second request per row, the same reasoning <see cref="EventListItemDto"/>
/// already gives for carrying venue and category names rather than only their ids.
/// </summary>
public sealed record TrendingEventDto(
    Guid Id,
    string Title,
    string CategoryName,

    /// <summary>The category's machine key, or null if an Admin added it. See ADR-0208.</summary>
    string? CategorySlug,
    string VenueName,
    string VenueCity,
    DateTimeOffset StartDate,
    decimal Price,
    string CoverImageUrl,

    /// <summary>
    /// How many participants have this event favourited - the social-proof figure the
    /// carousel exists to show, and the ordering it is sorted by.
    /// </summary>
    int FavouriteCount);
