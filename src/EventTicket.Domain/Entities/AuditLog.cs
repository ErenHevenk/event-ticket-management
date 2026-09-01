using EventTicket.Domain.Common;

namespace EventTicket.Domain.Entities;

/// <summary>
/// Append-only trace of the operations worth explaining after the fact:
/// publishing an event, issuing a ticket, admitting someone at the door.
/// </summary>
public class AuditLog : BaseEntity
{
    public Guid? UserId { get; set; }

    public required string Action { get; set; }

    public required string EntityName { get; set; }

    public Guid? EntityId { get; set; }

    public DateTimeOffset CreatedDate { get; set; }

    public User? User { get; set; }
}
