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

    /// <summary>Zero seats remain. Distinct from <see cref="NotEnoughSeatsForParty"/>, which
    /// still has some - "fully booked" would be misleading when three of five seats exist.</summary>
    public const string FullyBooked = "FULLY_BOOKED";

    /// <summary>Not published, or published but outside its window
    /// (<c>EventRules.IsRegistrationOpen</c>) - one code covering everything that rule refuses,
    /// the same way the message is already one sentence for all of them.</summary>
    public const string RegistrationNotOpen = "REGISTRATION_NOT_OPEN";

    /// <summary>
    /// A held ticket for this event already carries these attendee details, or two people in
    /// the same party were sent as the same person.
    /// </summary>
    public const string DuplicateAttendee = "DUPLICATE_ATTENDEE";

    /// <summary>
    /// A paid event's tickets are issued by checkout, not by this endpoint (ADR-0020 §3,
    /// ADR-0307) - free registration keeps working exactly as it always has, but a
    /// <c>Price &gt; 0</c> event has nothing here to fall back to until checkout exists.
    /// </summary>
    public const string EventNotFree = "EVENT_NOT_FREE";

    /// <summary>
    /// The seam <c>ICaptchaVerifier</c> exists for (ADR-0311) - unreachable today, since the
    /// only registered verifier always answers true. Kept next to the other checkout-adjacent
    /// codes rather than in its own file for one constant with one caller.
    /// </summary>
    public const string CaptchaVerificationFailed = "CAPTCHA_VERIFICATION_FAILED";
}
