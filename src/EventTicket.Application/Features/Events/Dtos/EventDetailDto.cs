using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Events.Dtos;

/// <summary>
/// One event in full: the detail page, and what a command answers with after writing.
/// The venue capacity is on it because the event form checks a typed capacity against it.
/// </summary>
public sealed record EventDetailDto(
    Guid Id,
    string Title,
    string? Description,
    /// <summary>The wide banner across the top of the page. Always present (ADR-0212).</summary>
    string CoverImageUrl,

    /// <summary>The portrait artwork beside the description. Always present (ADR-0212).</summary>
    string PosterImageUrl,
    Guid OrganizerId,
    string OrganizerName,
    Guid CategoryId,
    string CategoryName,

    /// <summary>The category's machine key, or null if an Admin added it. See ADR-0208.</summary>
    string? CategorySlug,
    Guid VenueId,
    string VenueName,
    string VenueAddress,
    int VenueCapacity,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity,

    /// <summary>What one ticket costs, in lira. Zero means free (ADR-0020 §3).</summary>
    decimal Price,
    EventStatus Status,

    /// <summary>
    /// Why an Admin sent this event back, or null. Only ever set on a Draft that has been
    /// rejected once and not yet resubmitted, so the organizer screens can show it beside
    /// the status without asking anywhere else what happened.
    /// </summary>
    string? RejectionReason,

    /// <summary>
    /// The attendee details registration collects for this event.
    ///
    /// A set, in a stable order rather than a meaningful one - it is sorted by the stored
    /// name so the same event always answers the same way, and a caller should ask whether a
    /// field is in it rather than where. Always contains <c>FirstName</c> and
    /// <c>Surname</c>, so it is never empty.
    /// </summary>
    IReadOnlyList<AttendeeField> RequiredAttendeeFields,

    DateTimeOffset CreatedDate);
