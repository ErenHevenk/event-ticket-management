namespace EventTicket.Application.Features.Cart;

/// <summary>
/// Stable reasons a cart change is refused - the same shape as <c>TicketErrorCodes</c> and
/// <c>CheckInErrorCodes</c>.
///
/// <para>
/// The cart's other refusal, a registration window that has closed, deliberately does
/// <b>not</b> live here: it is <c>TicketErrorCodes.RegistrationNotOpen</c>, the same code
/// registration, checkout and the waitlist give for the same rule. A second spelling of one
/// refusal is how a screen ends up handling three of the four doors it can arrive through.
/// </para>
/// </summary>
public static class CartErrorCodes
{
    /// <summary>
    /// The line would go over <c>CartRules.MaxQuantityPerLine</c>. Carries the quantity the
    /// line already holds as <c>cartLineQuantity</c>, so a translated screen can say the same
    /// thing the English sentence says rather than a vaguer version of it.
    /// </summary>
    public const string LineQuantityExceeded = "CART_LINE_QUANTITY_EXCEEDED";

    /// <summary>The key the held quantity goes out under. Part of the API contract.</summary>
    public const string LineQuantityKey = "cartLineQuantity";
}
