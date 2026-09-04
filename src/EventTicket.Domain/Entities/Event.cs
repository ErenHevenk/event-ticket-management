using EventTicket.Domain.Common;
using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Entities;

public class Event : BaseEntity
{
    public Guid OrganizerId { get; set; }
    public Guid VenueId { get; set; }
    public Guid CategoryId { get; set; }

    public required string Title { get; set; }

    /// <summary>
    /// Free text written by the organizer. The AI assistant may propose a draft for this
    /// field, but the organizer always edits and saves it themselves - nothing is published
    /// straight from the model.
    /// </summary>
    public string? Description { get; set; }

    public string? ImageUrl { get; set; }

    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset EndDate { get; set; }

    /// <summary>Registration window. Outside it no new ticket may be issued.</summary>
    public DateTimeOffset RegistrationStartDate { get; set; }
    public DateTimeOffset RegistrationEndDate { get; set; }

    public int Capacity { get; set; }

    public EventStatus Status { get; set; } = EventStatus.Draft;

    /// <summary>
    /// Why an Admin sent this event back, set when they reject a submission and shown to the
    /// organizer so they can fix it and resubmit. Cleared on the next submission: it explains
    /// the state the event is in now, not every state it has ever been in - the audit trail is
    /// where the history lives.
    ///
    /// Null whenever the event has not been rejected, which includes every event that has
    /// been rejected once and submitted again.
    /// </summary>
    public string? RejectionReason { get; set; }

    public DateTimeOffset CreatedDate { get; set; }

    public User? Organizer { get; set; }
    public Venue? Venue { get; set; }
    public Category? Category { get; set; }
    public ICollection<Ticket> Tickets { get; set; } = [];
    public ICollection<Feedback> Feedbacks { get; set; } = [];

    /// <summary>
    /// The attendee details registration must collect for this event - the organizer's
    /// selection, and the only thing that causes a participant to be asked for any of them.
    ///
    /// Fixed once the event leaves Draft; see <see cref="Rules.EventRules.RequiredFieldsAreMutable"/>.
    /// </summary>
    public ICollection<EventRequiredField> RequiredFields { get; set; } = [];
}
