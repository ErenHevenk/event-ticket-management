using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

/// <summary>
/// One participant waiting for a seat at a full event. Promoted into a real <see cref="Ticket"/>
/// (and removed) the moment a seat frees up, oldest entry first - see ADR-0302.
/// </summary>
public class WaitlistEntry : BaseEntity
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }

    public DateTimeOffset CreatedDate { get; set; }

    public Event? Event { get; set; }
    public User? User { get; set; }
}
