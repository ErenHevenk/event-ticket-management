namespace EventTicket.Domain.Enums;

public enum TicketStatus
{
    /// <summary>Issued and usable for exactly one check-in.</summary>
    Active = 1,

    /// <summary>Given back by the participant; its seat returns to the capacity pool.</summary>
    Cancelled = 2,

    /// <summary>Already used at the door. It can never be used a second time.</summary>
    CheckedIn = 3
}
