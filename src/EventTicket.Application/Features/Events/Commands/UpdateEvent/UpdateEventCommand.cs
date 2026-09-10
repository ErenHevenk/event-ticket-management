using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Enums;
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
    string CoverImageUrl,
    string PosterImageUrl,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    DateTimeOffset RegistrationStartDate,
    DateTimeOffset RegistrationEndDate,
    int Capacity,

    /// <summary>What one ticket costs, in lira. Zero means free (ADR-0020 §3).</summary>
    decimal Price,

    /// <summary>
    /// The attendee details registration must collect. FirstName and Surname are added if
    /// they are not in it, so an empty or absent set means "the two names only" rather than
    /// nothing at all - see AttendeeFieldRules.Normalize.
    /// </summary>
    IReadOnlyList<AttendeeField>? RequiredAttendeeFields) : IRequest<EventDetailDto>;
