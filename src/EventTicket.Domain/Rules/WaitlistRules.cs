namespace EventTicket.Domain.Rules;

public static class WaitlistRules
{
    /// <summary>The inverse of <see cref="TicketRules.HasSeatsLeft"/> - joining a waitlist
    /// only makes sense once there is genuinely nowhere left to register.</summary>
    public static bool IsFull(int capacity, int occupiedSeats) =>
        occupiedSeats >= capacity;
}
