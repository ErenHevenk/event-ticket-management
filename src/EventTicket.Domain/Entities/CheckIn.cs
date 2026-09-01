using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

/// <summary>
/// One successful admission. A ticket may have at most one of these, enforced by a
/// unique index on <see cref="TicketId"/> rather than by handler code alone.
/// </summary>
public class CheckIn : BaseEntity
{
    public Guid TicketId { get; set; }

    /// <summary>The Staff or Admin user who scanned the code.</summary>
    public Guid CheckedInBy { get; set; }

    public DateTimeOffset CheckedInDate { get; set; }

    public Ticket? Ticket { get; set; }
    public User? CheckedInByUser { get; set; }
}
