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
    public const int MaxTitleLength = 250;
    public const int MaxDescriptionLength = 8000;
    public const int MaxImageUrlLength = 1000;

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
    public static bool CanBeManagedBy(Guid organizerId, Guid userId, UserRole role) =>
        role is UserRole.Admin || organizerId == userId;

    /// <inheritdoc cref="CanBeManagedBy(Guid, Guid, UserRole)"/>
    public static bool CanBeManagedBy(Event @event, Guid userId, UserRole role) =>
        CanBeManagedBy(@event.OrganizerId, userId, role);

    /// <summary>An event must end after it starts, and registration must close by the time it starts.</summary>
    public static bool HasCoherentSchedule(Event @event) =>
        @event.EndDate > @event.StartDate
        && @event.RegistrationEndDate > @event.RegistrationStartDate
        && @event.RegistrationEndDate <= @event.StartDate;

    /// <summary>
    /// The same schedule check, from the four values rather than from an entity, so a
    /// command can be checked before anything is built out of it.
    /// </summary>
    public static bool HasCoherentSchedule(
        DateTimeOffset startDate,
        DateTimeOffset endDate,
        DateTimeOffset registrationStartDate,
        DateTimeOffset registrationEndDate) =>
        endDate > startDate
        && registrationEndDate > registrationStartDate
        && registrationEndDate <= startDate;

    /// <summary>
    /// Whether an event in this status is occupying its venue.
    ///
    /// A draft has not committed to anything - two organizers may both be sketching the same
    /// evening, and whichever publishes first takes the room. A cancelled event has given the
    /// room back. Everything else is standing in it.
    /// </summary>
    public static bool HoldsTheVenue(EventStatus status) =>
        status is not (EventStatus.Draft or EventStatus.Cancelled);

    /// <summary>
    /// Whether two time ranges collide, treating each as half-open: <c>[start, end)</c>.
    ///
    /// Half-open is what makes back-to-back bookings legal. A workshop that ends at 12:00 and
    /// a talk that starts at 12:00 do not overlap, which is how a room is actually used.
    /// </summary>
    public static bool Overlaps(
        DateTimeOffset startA,
        DateTimeOffset endA,
        DateTimeOffset startB,
        DateTimeOffset endB) =>
        startA < endB && startB < endA;

    /// <summary>
    /// The status transitions the lifecycle allows.
    ///
    /// Draft is where an event is written; publishing makes it public; registration closes
    /// either on its own or by hand; the event happens and is completed; and it may be called
    /// off at any point before that. Completed and Cancelled are terminal - an event that
    /// happened cannot un-happen, and a cancelled one is not resurrected, it is replaced.
    /// There is no way back to Draft: participants have already seen it.
    /// </summary>
    public static bool CanTransitionTo(EventStatus from, EventStatus to) => (from, to) switch
    {
        (EventStatus.Draft, EventStatus.Published) => true,
        (EventStatus.Draft, EventStatus.Cancelled) => true,

        (EventStatus.Published, EventStatus.RegistrationClosed) => true,
        (EventStatus.Published, EventStatus.Completed) => true,
        (EventStatus.Published, EventStatus.Cancelled) => true,

        (EventStatus.RegistrationClosed, EventStatus.Completed) => true,
        (EventStatus.RegistrationClosed, EventStatus.Cancelled) => true,

        _ => false
    };

    /// <summary>
    /// Whether the details of an event may still be edited. An event that has happened is a
    /// record of what happened, and a cancelled one is closed; neither is rewritten.
    /// </summary>
    public static bool IsEditable(EventStatus status) =>
        status is EventStatus.Draft or EventStatus.Published or EventStatus.RegistrationClosed;

    /// <summary>
    /// Whether an event's capacity may be set to this number, given how many seats are
    /// already held. Cutting capacity below the tickets already issued would strand people
    /// who hold one.
    /// </summary>
    public static bool CanResizeTo(int newCapacity, int seatsAlreadyHeld) =>
        IsCapacityValid(newCapacity) && newCapacity >= seatsAlreadyHeld;

    /// <summary>
    /// A door will only open for an event that is actually on. Drafts are not public yet;
    /// a cancelled event has been called off. Completed still admits late arrivals.
    /// </summary>
    public static bool AllowsCheckIn(EventStatus status) =>
        status is EventStatus.Published
            or EventStatus.RegistrationClosed
            or EventStatus.Completed;
}
