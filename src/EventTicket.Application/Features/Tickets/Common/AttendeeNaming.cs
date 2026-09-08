namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// The one display name a ticket answers with - shared by registration and by
/// <c>GetTicketDetailsQueryHandler</c>/<c>GetUserTicketsQueryHandler</c>, so the fallback
/// behaves identically everywhere a ticket's attendee is shown. Takes plain strings rather
/// than a <c>Ticket</c> so a caller reading a projected, not-yet-materialised shape (as both
/// query handlers do) never has to construct a throwaway entity just to ask this question.
/// </summary>
internal static class AttendeeNaming
{
    /// <summary>
    /// The snapshot if there is one, the account holder's own name otherwise. The fallback is
    /// what every ticket answered with before attendee details existed - an old registration,
    /// or a waitlist promotion, which still issues with no attendee ever asked - so a ticket
    /// with nothing snapshotted keeps showing exactly what it always showed rather than a
    /// blank space.
    /// </summary>
    public static string Resolve(string? attendeeFirstName, string? attendeeSurname, string accountName) =>
        attendeeFirstName is { Length: > 0 } || attendeeSurname is { Length: > 0 }
            ? $"{attendeeFirstName} {attendeeSurname}".Trim()
            : accountName;
}
