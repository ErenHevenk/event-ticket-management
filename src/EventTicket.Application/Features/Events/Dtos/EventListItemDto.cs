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
    Guid VenueId,
    string VenueName,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity,
    EventStatus Status,
    string? ImageUrl);
