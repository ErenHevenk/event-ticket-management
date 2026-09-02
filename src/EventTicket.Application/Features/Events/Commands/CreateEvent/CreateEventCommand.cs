using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Commands.CreateEvent;

/// <summary>
/// Creates an event as a Draft. The organizer is taken from the bearer token, never from the
/// body, so nobody can file an event under somebody else's name.
///
/// A draft is private to its organizer and does not reserve its venue. It becomes public,
/// and takes the room, only when it is published.
/// </summary>
public sealed record CreateEventCommand(
    Guid VenueId,
    Guid CategoryId,
    string Title,
    string? Description,
    string? ImageUrl,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity) : IRequest<EventDetailDto>;
