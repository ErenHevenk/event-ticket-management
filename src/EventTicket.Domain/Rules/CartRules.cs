namespace EventTicket.Domain.Rules;

/// <summary>
/// What a cart line is allowed to say. Deliberately small, because a cart is a statement of
/// intent rather than a claim on anything - see ADR-0020 §4.
/// </summary>
public static class CartRules
{
    /// <summary>
    /// The most tickets one cart line may ask for.
    ///
    /// <para>
    /// <b>This is input validation, not the rule.</b> ADR-0019 caps a person at ten tickets per
    /// person per event, and that cap counts tickets they <i>already hold</i> as well as the ones
    /// they are buying - which a cart cannot know without asking a question whose answer is stale
    /// before it renders. The cap is decided and guaranteed at checkout, under the event row
    /// lock (#108, <c>TicketRegistrar.ValidateAndIssueAsync</c>).
    /// </para>
    ///
    /// <para>
    /// One constant, not two that happen to match: a cart that accepts twelve and a checkout
    /// that refuses them is a worse experience than a cart that says no at the moment the
    /// number is typed, and the only way that can never drift apart is to share the number.
    /// </para>
    /// </summary>
    public const int MaxQuantityPerLine = TicketRules.MaxTicketsPerPersonPerEvent;

    /// <summary>The fewest a line may ask for. A line of zero is a removal, not a quantity.</summary>
    public const int MinQuantityPerLine = 1;

    /// <summary>Whether a quantity is one a line may carry at all.</summary>
    public static bool IsQuantityInRange(int quantity) =>
        quantity is >= MinQuantityPerLine and <= MaxQuantityPerLine;

    /// <summary>
    /// What a line's quantity becomes when the same event is added again.
    ///
    /// <para>
    /// Adding four to a line of eight asks for twelve, which is over the bound. It does not
    /// silently clamp to ten and it does not throw here: this returns the requested total and
    /// the caller decides, so the participant is told what they asked for was refused rather
    /// than quietly given something else. Clamping is the failure mode this exists to avoid -
    /// a cart that says ten when you asked for twelve has lied to you about your own order.
    /// </para>
    /// </summary>
    public static int CombinedQuantity(int existing, int added) => existing + added;
}
