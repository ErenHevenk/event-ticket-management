using EventTicket.Domain.Common;
using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Entities;

public class Ticket : BaseEntity
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }

    /// <summary>Human-readable reference shown on the ticket, e.g. "EVT-2026-000123".</summary>
    public required string TicketNumber { get; set; }

    /// <summary>
    /// The opaque secret encoded into the QR image. It is what the door scans, so it is
    /// unique, unguessable, and never derived from the ticket number.
    /// </summary>
    public required string QrToken { get; set; }

    public TicketStatus Status { get; set; } = TicketStatus.Active;

    public DateTimeOffset CreatedDate { get; set; }

    /// <summary>
    /// Guards against two doors checking the same ticket in at the same moment: the update
    /// carries the version it read, and the second writer loses.
    /// </summary>
    public uint Version { get; set; }

    public Event? Event { get; set; }
    public User? User { get; set; }
    public CheckIn? CheckIn { get; set; }
}
