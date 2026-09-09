using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

/// <summary>
/// One participant marking one event as a favourite. Says nothing about capacity and claims no
/// seat - a favourited event that later sells out, closes, or is cancelled is still favourited
/// (#106). Unlike a <see cref="WaitlistEntry"/> or a <see cref="CartItem"/>, nothing here is
/// promoted or converted into anything else; it exists only to answer "did this participant
/// mark this event" and to list every event they have.
/// </summary>
public class Favourite : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid EventId { get; set; }

    public DateTimeOffset CreatedDate { get; set; }

    public User? User { get; set; }
    public Event? Event { get; set; }
}
