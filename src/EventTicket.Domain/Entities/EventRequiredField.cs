using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Entities;

/// <summary>
/// One attendee detail an event requires at registration - a row of the child table that
/// holds the organizer's selection.
///
/// The only entity in the model without a surrogate key, and deliberately: the natural key
/// <c>(event_id, field)</c> is the whole row, and making it the primary key is what stops an
/// event asking for nationality twice. A <c>Guid Id</c> here would buy nothing and would
/// still need a unique index over the same two columns to say the thing the key already says.
/// </summary>
public class EventRequiredField
{
    public Guid EventId { get; set; }

    public AttendeeField Field { get; set; }

    public Event? Event { get; set; }
}
