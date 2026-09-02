using EventTicket.Application.Features.Events.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Events.Commands.UpdateEvent;

/// <summary>
/// Rewrites the details of an event its organizer still owns. The status is not changed
/// here - publishing, closing registration, completing and cancelling are their own
/// commands, because each has its own conditions.
/// </summary>
public sealed record UpdateEventCommand(
    Guid Id,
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
