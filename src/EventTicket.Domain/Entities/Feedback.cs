using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

/// <summary>
/// A participant's rating and optional comment on an event they actually attended.
/// One row per user per event, enforced by a unique index on (EventId, UserId).
/// </summary>
public class Feedback : BaseEntity
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }

    /// <summary>Whole stars, 1 to 5. Also constrained in the database.</summary>
    public int Rating { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedDate { get; set; }

    public Event? Event { get; set; }
    public User? User { get; set; }
}
