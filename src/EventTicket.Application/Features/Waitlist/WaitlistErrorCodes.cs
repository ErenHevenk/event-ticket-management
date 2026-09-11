namespace EventTicket.Application.Features.Waitlist;

/// <summary>
/// Stable reasons a waitlist join is refused - the same shape as <c>TicketErrorCodes</c> and
/// <c>CheckInErrorCodes</c>.
/// </summary>
public static class WaitlistErrorCodes
{
    /// <summary>
    /// The caller already holds a seat on this event's waitlist. Thrown from two places for
    /// the same fact - a sequential check ahead of the insert, and a unique-constraint
    /// violation from two joins racing each other - and both carry this code so a client
    /// sees one answer regardless of which path caught it.
    /// </summary>
    public const string AlreadyWaiting = "ALREADY_ON_WAITLIST";
}
