namespace EventTicket.Application.Features.Venues.Dtos;

/// <summary>
/// A venue as the venue list and the event form's venue selector show it. Capacity is on
/// it because the organizer needs to see the ceiling while typing an event capacity.
/// </summary>
public sealed record VenueDto(
    Guid Id,
    string Name,
    string Address,
    string City,
    int Capacity);
