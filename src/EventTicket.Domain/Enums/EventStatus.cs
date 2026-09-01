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
    Cancelled = 5
}
