using EventTicket.Application.Common.Exceptions;

namespace EventTicket.Application.Features.Tickets;

/// <summary>
/// Registration's refusals, each one naming the event it was about.
///
/// <para>
/// Registering for one event does not need this: the caller put the event in the URL, so a
/// 409 can only be about that one. <b>Checkout does.</b> A cart holds several lines and no
/// seats (ADR-0020 §4), so buying it registers several events in one call and any one of them
/// can be refused - the window closed, it filled up, the participant is already at the cap for
/// that one. Without the id, "Registration is not open for this event" tells a screen the
/// reason and not the row, and the only honest thing it can then say is that something went
/// wrong somewhere.
/// </para>
///
/// <para>
/// One place spells the key, rather than five call sites each writing <c>"eventId"</c> and one
/// of them eventually writing <c>"EventId"</c>. The key is part of the published contract; it
/// is documented under registration in <c>docs/API_CONTRACTS.md</c>.
/// </para>
/// </summary>
internal static class RegistrationConflicts
{
    /// <summary>The name this id goes out under. Part of the API contract, not an internal.</summary>
    public const string EventIdKey = "eventId";

    /// <summary>
    /// A refusal that belongs to <paramref name="eventId"/>. <paramref name="errorCode"/> is
    /// optional so a future refusal is not forced to invent one before it has a caller that
    /// needs it - every refusal today carries one (#186), but naming the event and naming the
    /// reason stay two separate decisions.
    /// </summary>
    public static ConflictException ForEvent(
        Guid eventId,
        string message,
        string? errorCode = null) =>
        new(message, errorCode, new Dictionary<string, object?> { [EventIdKey] = eventId });
}
