using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Rules;

/// <summary>
/// Pure predicates for the event lifecycle. They take everything they need as arguments so
/// they can be unit tested without a database, and so a handler cannot accidentally answer
/// the question differently from the next handler.
/// </summary>
public static class EventRules
{
    /// <summary>Rule 2: capacity is a positive seat count.</summary>
    public static bool IsCapacityValid(int capacity) => capacity > 0;

    /// <summary>Rule 3: an event may not be published beyond the seats the venue physically has.</summary>
    public static bool FitsInVenue(int eventCapacity, int venueCapacity) => eventCapacity <= venueCapacity;

    /// <summary>Rule 1: participants only ever see events that left Draft.</summary>
    public static bool IsVisibleToParticipants(EventStatus status) => status is not EventStatus.Draft;

    /// <summary>Rule 8: registration is open only while published and inside the window.</summary>
    public static bool IsRegistrationOpen(Event @event, DateTimeOffset now) =>
        @event.Status is EventStatus.Published
        && now >= @event.RegistrationStartDate
        && now <= @event.RegistrationEndDate;

    /// <summary>Rule 11: an organizer manages their own events, an admin manages all of them.</summary>
    public static bool CanBeManagedBy(Event @event, Guid userId, UserRole role) =>
        role is UserRole.Admin || @event.OrganizerId == userId;

    /// <summary>An event must end after it starts, and registration must close by the time it starts.</summary>
    public static bool HasCoherentSchedule(Event @event) =>
        @event.EndDate > @event.StartDate
        && @event.RegistrationEndDate > @event.RegistrationStartDate
        && @event.RegistrationEndDate <= @event.StartDate;

    /// <summary>
    /// A door will only open for an event that is actually on. Drafts are not public yet;
    /// a cancelled event has been called off. Completed still admits late arrivals.
    /// </summary>
    public static bool AllowsCheckIn(EventStatus status) =>
        status is EventStatus.Published
            or EventStatus.RegistrationClosed
            or EventStatus.Completed;
}
