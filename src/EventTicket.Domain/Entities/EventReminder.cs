using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

/// <summary>
/// One reminder email to one account about one event (the Event reminder notifications bonus,
/// ADR-0213). It exists so a reminder goes out once: the scheduler writes this row, commits it,
/// and only then sends, so a restart - or a second instance racing the first - finds the row
/// and sends nothing.
///
/// <see cref="EventStartDate"/> is the start the reminder was about, not a copy kept for show.
/// A Published event's dates can still be edited, and a reminder that said "Thursday at 13:00"
/// is wrong once the event moves to Saturday; the new start is a different key, so the moved
/// event is reminded again when its own window opens.
/// </summary>
public class EventReminder : BaseEntity
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }

    /// <summary>The event's start date at the moment this reminder was claimed.</summary>
    public DateTimeOffset EventStartDate { get; set; }

    /// <summary>
    /// When the row was claimed, which is immediately before the send. A send that then failed
    /// is logged, not retried - see ADR-0213 on why at most once.
    /// </summary>
    public DateTimeOffset SentDate { get; set; }

    public Event? Event { get; set; }
    public User? User { get; set; }
}
