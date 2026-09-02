namespace EventTicket.Application.Features.CheckIn;

/// <summary>
/// Stable reasons a door scan is refused. The message is for a person; these are for a
/// scanner that has to play a different sound for "already used" than for "cancelled".
/// </summary>
public static class CheckInErrorCodes
{
    public const string TicketCancelled = "TICKET_CANCELLED";
    public const string TicketAlreadyCheckedIn = "TICKET_ALREADY_CHECKED_IN";
    public const string EventNotAdmitting = "EVENT_NOT_ADMITTING";
}
