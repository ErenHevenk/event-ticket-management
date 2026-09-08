namespace EventTicket.Application.Features.Tickets;

/// <summary>
/// Stable reasons a registration is refused - the same shape as <c>CheckInErrorCodes</c>, for
/// a caller that has to tell "you're already at the cap" apart from "there's no room left".
/// </summary>
public static class TicketErrorCodes
{
    public const string PersonalCapExceeded = "PERSONAL_CAP_EXCEEDED";
    public const string NotEnoughSeatsForParty = "NOT_ENOUGH_SEATS_FOR_PARTY";
    public const string MissingRequiredAttendeeField = "MISSING_REQUIRED_ATTENDEE_FIELD";
}
