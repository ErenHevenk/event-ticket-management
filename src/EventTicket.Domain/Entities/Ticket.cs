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

    /// <summary>
    /// The attendee this ticket is actually for, snapshotted at the moment it is issued -
    /// never read from <see cref="User"/> later. A ticket bought for a friend has no profile
    /// to join against, and a profile edited after the fact must not silently rewrite a ticket
    /// already issued (ADR-0306). All six are nullable regardless of what an event's own
    /// required-field set (#77) asks for, because that set is not known at this layer and a
    /// column has no way to say "not applicable to this ticket" other than null.
    /// </summary>
    public string? AttendeeFirstName { get; set; }

    public string? AttendeeSurname { get; set; }

    /// <summary>A birth date, not an age - see ADR-0019 decision 3. Age is derived where it is shown.</summary>
    public DateOnly? AttendeeDateOfBirth { get; set; }

    public Gender? AttendeeGender { get; set; }

    public Nationality? AttendeeNationality { get; set; }

    /// <summary>
    /// A national ID (TC kimlik) or passport number, raw. Never leaves a handler unmasked -
    /// masked to its last four digits at the DTO boundary - and never collected unless the
    /// event's field set asked for it (ADR-0019 decision 5).
    /// </summary>
    public string? AttendeeIdNumber { get; set; }

    /// <summary>
    /// What this ticket actually cost, snapshotted from <see cref="Event.Price"/> the moment
    /// it was issued - never read from the event later (ADR-0020 §1, ADR-0307). A price raised
    /// in March must not silently rewrite what somebody paid in January, and a revenue figure
    /// must not move without a row being touched. Zero for every free registration, which is
    /// every ticket issued before this column existed.
    /// </summary>
    public decimal PricePaid { get; set; }

    /// <summary>
    /// Ties every ticket bought together in one checkout to the same value - enough to show a
    /// receipt and to group "these five were one purchase" on My tickets. Null for a ticket
    /// issued by free registration or a waitlist promotion; there is no purchase to reference
    /// (ADR-0020 §9, ADR-0307). Deliberately not a foreign key to an <c>Order</c> table - see
    /// the ADR for why one does not exist.
    /// </summary>
    public Guid? PurchaseId { get; set; }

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
