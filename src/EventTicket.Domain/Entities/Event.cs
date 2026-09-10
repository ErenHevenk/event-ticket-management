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

    /// <summary>
    /// The wide banner across the top of the event page. Required, and a URL rather than an
    /// upload (ADR-0212).
    /// </summary>
    public required string CoverImageUrl { get; set; }

    /// <summary>
    /// The portrait artwork beside the description. A different photograph from the cover, not
    /// a smaller copy of it, which is why it is a column of its own (ADR-0212).
    /// </summary>
    public required string PosterImageUrl { get; set; }

    public DateTimeOffset StartDate { get; set; }
    public DateTimeOffset EndDate { get; set; }

    /// <summary>Registration window. Outside it no new ticket may be issued.</summary>
    public DateTimeOffset RegistrationStartDate { get; set; }
    public DateTimeOffset RegistrationEndDate { get; set; }

    public int Capacity { get; set; }

    /// <summary>
    /// What one ticket to this event costs, in Turkish lira. <b>Zero means free</b>, and a free
    /// event skips checkout entirely - the participant registers exactly the way they do today
    /// (ADR-0020 §3).
    ///
    /// <c>decimal</c> and <c>numeric(10,2)</c>, never a floating-point type: money that does not
    /// add up exactly becomes a total nobody can reconcile, and the reconciling happens in
    /// somebody else's module.
    ///
    /// Not nullable. "We do not know the price" is not true of any row - every event that
    /// existed before this field was free, and the migration says so.
    ///
    /// There is no currency column, deliberately: one with the same value in every row looks
    /// like support for several and is not (ADR-0020 §2). The symbol is the frontend's, and
    /// follows the chosen language.
    ///
    /// <b>A ticket never reads this to find out what it cost.</b> It carries its own
    /// <c>PricePaid</c>, snapshotted when it was issued, so raising the price in March cannot
    /// silently rewrite what somebody paid in January (ADR-0020 §1). That column is Intern 3's.
    /// </summary>
    public decimal Price { get; set; }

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
