using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Rules;

public static class TicketRules
{
    /// <summary>
    /// Rule 4: capacity counts seats that are actually held. A cancelled ticket has given
    /// its seat back, so it must not be counted here.
    /// </summary>
    public static bool HasSeatsLeft(int capacity, int activeOrCheckedInTicketCount) =>
        activeOrCheckedInTicketCount < capacity;

    /// <summary>Statuses that still occupy a seat.</summary>
    public static bool OccupiesSeat(TicketStatus status) =>
        status is TicketStatus.Active or TicketStatus.CheckedIn;

    /// <summary>Rules 6 and 7: only an Active ticket opens the door, and only once.</summary>
    public static bool CanBeCheckedIn(TicketStatus status) => status is TicketStatus.Active;

    /// <summary>A participant can hand back a ticket only before it has been used.</summary>
    public static bool CanBeCancelled(TicketStatus status) => status is TicketStatus.Active;
}
