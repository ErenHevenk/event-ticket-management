namespace EventTicket.Domain.Enums;

public enum EventStatus
{
    /// <summary>Visible to its organizer only. Participants must never see it.</summary>
    Draft = 1,

    /// <summary>Public and open for registration inside the registration window.</summary>
    Published = 2,

    /// <summary>Still public, but no new tickets may be issued.</summary>
    RegistrationClosed = 3,

    /// <summary>The event has happened. Feedback becomes possible only from here.</summary>
    Completed = 4,

    /// <summary>Called off. No registration, no check-in, no feedback.</summary>
    Cancelled = 5,

    /// <summary>
    /// Submitted by its organizer and waiting for an Admin to approve it. Not public: a
    /// participant can no more see this than a draft.
    ///
    /// Appended rather than slotted in between Draft and Published. The values are stored as
    /// strings (ADR-0006), so the number is free, and appending keeps the diff readable.
    ///
    /// A submitted event <b>is</b> holding its venue - submitting is the moment the room is
    /// claimed, not approving. See ADR-0206.
    /// </summary>
    PendingApproval = 6
}
