using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Rules;

/// <summary>
/// When an event's ticket holders are reminded that it is coming up (ADR-0213).
///
/// Pure, like <see cref="EventRules"/>: the scheduler asks it about every candidate after the
/// query has narrowed them down, so the answer is decided here and pinned by tests that never
/// open a database.
/// </summary>
public static class EventReminderRules
{
    /// <summary>
    /// How long before the start the reminder goes out. Configurable per deployment
    /// (<c>EventReminders:LeadTime</c>); this is the default the team agreed on.
    /// </summary>
    public static readonly TimeSpan DefaultLeadTime = TimeSpan.FromHours(24);

    /// <summary>
    /// Whether an event in this status is still going ahead with people holding seats for it.
    ///
    /// Published and RegistrationClosed both are - closing registration stops new tickets, not
    /// the event. A Draft or a submission has no ticket holders, a Cancelled event is not
    /// happening, and a Completed one has already happened.
    /// </summary>
    public static bool IsRemindable(EventStatus status) =>
        status is EventStatus.Published or EventStatus.RegistrationClosed;

    /// <summary>
    /// Whether the reminder for this event is due now: the event is going ahead, its window has
    /// opened, and it has not started yet.
    ///
    /// The window opens <paramref name="leadTime"/> before the start and stays open until the
    /// start itself, so somebody who buys a ticket six hours before is reminded at once rather
    /// than skipped - decided with the product owner, even though their ticket email has only
    /// just arrived. Once the event has started, a reminder would only be noise.
    /// </summary>
    public static bool IsDue(
        EventStatus status,
        DateTimeOffset startDate,
        DateTimeOffset now,
        TimeSpan leadTime) =>
        IsRemindable(status)
        && now >= startDate - leadTime
        && now < startDate;
}
