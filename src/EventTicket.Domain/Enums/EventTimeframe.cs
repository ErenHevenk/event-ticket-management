namespace EventTicket.Domain.Enums;

/// <summary>
/// Which side of "now" an event sits on. Derived from <c>EndDate</c> rather than from
/// <see cref="EventStatus"/> - see ADR-0020 §7. Never stored: this is a question asked of a
/// row, not a column on it.
/// </summary>
public enum EventTimeframe
{
    /// <summary>Has not finished yet. Includes an event that is running right now.</summary>
    Upcoming = 1,

    /// <summary>Has finished, whatever the status column currently says.</summary>
    Past = 2
}
