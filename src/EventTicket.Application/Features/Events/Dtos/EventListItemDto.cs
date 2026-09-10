using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Events.Dtos;

/// <summary>
/// One row of an event list. Carries the venue and category names so a list screen does not
/// have to fetch them separately, and the status so it can render its badge.
/// </summary>
public sealed record EventListItemDto(
    Guid Id,
    string Title,
    Guid CategoryId,
    string CategoryName,

    /// <summary>The category's machine key, or null if an Admin added it. See ADR-0208.</summary>
    string? CategorySlug,
    Guid VenueId,
    string VenueName,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity,

    /// <summary>
    /// What one ticket costs, in lira. Zero means free (ADR-0020 §3).
    ///
    /// On the list shape as well as the detail one, unlike requiredAttendeeFields: this is a
    /// scalar column on events, so it costs no join per row, and a participant deciding what
    /// to open needs it in front of them.
    /// </summary>
    decimal Price,
    EventStatus Status,

    /// <summary>
    /// Why an Admin sent it back, or null. On the list as well as the detail because the
    /// organizer grid is where they decide what to do next, and "fix this and resubmit" is
    /// not an instruction they can act on without it.
    /// </summary>
    string? RejectionReason,

    /// <summary>
    /// Both photographs, on the list shape as well as the detail one. They are scalar columns
    /// on events, so they cost no join per row - the reason requiredAttendeeFields is kept off
    /// the list does not apply to them. A card shows the cover; the poster is here so the page
    /// it opens has it without a second read (ADR-0212).
    /// </summary>
    string CoverImageUrl,
    string PosterImageUrl);
