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

    /// <summary>
    /// Long enough for an Admin to say what is wrong, short enough that the column is not a
    /// second description field. The reject validator and <c>events.rejection_reason</c>
    /// share this number.
    /// </summary>
    public const int MaxRejectionReasonLength = 500;

    /// <summary>Rule 2: capacity is a positive seat count.</summary>
    public static bool IsCapacityValid(int capacity) => capacity > 0;

    /// <summary>
    /// A ticket price is zero or more, and zero means free (ADR-0020 §3).
    ///
    /// Deliberately not the same shape as <see cref="IsCapacityValid"/>: a capacity of zero is
    /// an event nobody can attend and is refused, while a price of zero is the normal case and
    /// the one every event had before this field existed.
    /// </summary>
    public static bool IsPriceValid(decimal price) => price >= 0;

    /// <summary>
    /// Whether this event is paid for. The one place the "zero means free" reading lives, so a
    /// screen or a handler asks rather than repeating <c>price > 0</c> and eventually
    /// disagreeing about it - checkout is skipped entirely for a free event.
    /// </summary>
    public static bool IsPaid(decimal price) => price > 0;

    /// <summary>Rule 3: an event may not be published beyond the seats the venue physically has.</summary>
    public static bool FitsInVenue(int eventCapacity, int venueCapacity) => eventCapacity <= venueCapacity;

    /// <summary>
    /// Rule 1, and the cancelled-event hide: participants only ever see events that are
    /// actually on.
    ///
    /// Three statuses are hidden, not one. A draft is its organizer's private working copy; a
    /// submitted event is one an Admin has not decided about yet, and showing it would reach
    /// the public without the approval ADR-0016 exists to require; a cancelled event has been
    /// called off, and leaving it in the catalogue with a badge is asking the reader to
    /// notice a status rather than taking it off the board.
    ///
    /// Written as a negative, like HoldsTheVenue, so a new status is visible unless it is
    /// named here. GetPublicEventsQueryHandler repeats this in SQL because the predicate
    /// cannot be translated; the two are pinned together by a handler test.
    /// </summary>
    public static bool IsVisibleToParticipants(EventStatus status) =>
        status is not (EventStatus.Draft or EventStatus.PendingApproval or EventStatus.Cancelled);

    /// <summary>
    /// Whether an event still belongs on any screen. Cancelled is off the board for every
    /// role — organizer, Admin and ticket holder — so a called-off row cannot linger in My
    /// events, My tickets, favourites, reports, the dashboard, or a direct link (ADR-0511).
    /// The row stays in the database; only the read paths that paint a screen refuse it.
    /// </summary>
    public static bool IsOnTheBoard(EventStatus status) =>
        status is not EventStatus.Cancelled;

    /// <summary>Rule 8: registration is open only while published and inside the window.</summary>
    public static bool IsRegistrationOpen(Event @event, DateTimeOffset now) =>
        @event.Status is EventStatus.Published
        && now >= @event.RegistrationStartDate
        && now <= @event.RegistrationEndDate;

    /// <summary>
    /// Whether an event has finished, which is the whole of the past/upcoming split
    /// (ADR-0020 §7). One comparison against a column that is always right - status is a
    /// different question, and an event that ended an hour ago is past whatever its row says.
    ///
    /// The boundary is half-open, the same convention as Overlaps and for the same reason
    /// (ADR-0202): an event occupies [StartDate, EndDate), so at exactly EndDate it is over.
    /// An event ending at 12:00 is past at 12:00, not at 12:00:00.001.
    ///
    /// GetPublicEventsQueryHandler repeats this in SQL because a predicate cannot be
    /// translated; a handler test pins the two together.
    /// </summary>
    public static bool HasEnded(DateTimeOffset endDate, DateTimeOffset now) => endDate <= now;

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
    /// evening, and whichever submits first takes the room. A cancelled event has given the
    /// room back. Everything else is standing in it, <b>including a submitted event waiting
    /// for approval</b>: submitting is the moment the room is claimed, so that an Admin
    /// approving can never be refused for a clash they can neither see nor fix (ADR-0206).
    ///
    /// Written as a negative on purpose, and worth knowing when adding a status: a new value
    /// holds the venue unless it is named here. <c>PendingApproval</c> wanting to hold it is
    /// why this line did not have to change when it was added - but that was checked, not
    /// assumed, and <c>VenueAvailability.FindConflictAsync</c> repeats the same rule in SQL.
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
    /// Draft is where an event is written; its organizer submits it; an Admin approves it and
    /// only then is it public; registration closes either on its own or by hand; the event
    /// happens and is completed; and it may be called off at any point before that. Completed
    /// and Cancelled are terminal - an event that happened cannot un-happen, and a cancelled
    /// one is not resurrected, it is replaced.
    ///
    /// <b><c>Draft -> Published</c> is not here</b>, and its absence is what ADR-0016 amounts
    /// to in code: nothing reaches the public without an Admin saying so, enforced by this
    /// table rather than by a check somebody could forget to call. That holds for an Admin
    /// too - an Admin who wrote an event submits it and then approves it.
    ///
    /// The one way back to Draft is an Admin rejecting a submission, which is why a rejected
    /// event is editable again and carries the reason it came back.
    /// </summary>
    public static bool CanTransitionTo(EventStatus from, EventStatus to) => (from, to) switch
    {
        (EventStatus.Draft, EventStatus.PendingApproval) => true,
        (EventStatus.Draft, EventStatus.Cancelled) => true,

        (EventStatus.PendingApproval, EventStatus.Published) => true,
        (EventStatus.PendingApproval, EventStatus.Draft) => true,
        // An event that has fallen through should not wait on an Admin to reject it before
        // its organizer can call it off - and this is how they give the room back.
        (EventStatus.PendingApproval, EventStatus.Cancelled) => true,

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
    ///
    /// A submitted event is not editable either, for a different reason: an Admin is reading
    /// it in order to decide about it, and an organizer who could move the date or the venue
    /// underneath them would be approved for something that no longer exists. The way out is
    /// to cancel it, or to wait for the Admin - who returns it to Draft if they reject it.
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
    /// Whether the set of attendee details this event requires may still be changed.
    ///
    /// Only while it is a Draft. The set is fixed from the moment the event is submitted,
    /// which is the same seam that claims the venue (ADR-0206) and for the same reason: it is
    /// the last point at which the organizer is still the only person affected by a change.
    ///
    /// Adding a field to an event that already has forty registrations means forty tickets
    /// that do not carry it, and no honest way to fill them in - a detail nobody was asked
    /// for cannot be recovered afterwards. Dropping one is no better: the tickets already
    /// hold the answers, so taking the field off the event does not take back what it
    /// collected. A rejection returns the event to Draft and with it the ability to change
    /// the set, which is what makes "the Admin wants an ID number collected" something the
    /// organizer can actually act on. See ADR-0207.
    ///
    /// Narrower than <see cref="IsEditable"/> on purpose: a Published event may still have
    /// its title fixed and its capacity raised, and neither of those strands a ticket that
    /// has already been issued.
    /// </summary>
    public static bool RequiredFieldsAreMutable(EventStatus status) =>
        status is EventStatus.Draft;

    /// <summary>
    /// A door will only open for an event that is actually on. Drafts are not public yet;
    /// a cancelled event has been called off. Completed still admits late arrivals.
    /// </summary>
    public static bool AllowsCheckIn(EventStatus status) =>
        status is EventStatus.Published
            or EventStatus.RegistrationClosed
            or EventStatus.Completed;
}
