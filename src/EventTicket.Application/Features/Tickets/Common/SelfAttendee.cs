using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// The one attendee in a party known to be the account holder, and the only place ADR-0022's
/// two deferred fields may be read from the caller's own profile (#155, #156).
///
/// <para>
/// <b>Which entry that is, is never guessed.</b> Registration knows it only for the entry the
/// caller did not send - the synthesized, unattributed one. Checkout knows it because the order
/// says so, through <c>CheckoutLine.SelfIndex</c>. A sent entry nobody marked may be a friend,
/// who has no profile to read, and borrowing the caller's identity number for somebody else's
/// ticket is the mistake #78 exists to prevent.
/// </para>
///
/// <para>
/// <b>Only the fields the event asked for, and only where the entry left them empty.</b> What
/// the entry carries wins - a participant may travel on a passport rather than the number on
/// their profile. A field the event never asked for is never taken, whatever the profile
/// holds: ADR-0019 §5, not collected and never stored.
/// </para>
///
/// <para>
/// The name, date of birth and gender are not touched. The name already falls back at read
/// time through <see cref="AttendeeNaming.Resolve"/>, and the other two are never deferred -
/// the profile gate has already required them of the caller, and a form asks for them in the
/// open.
/// </para>
/// </summary>
internal static class SelfAttendee
{
    /// <summary>
    /// ADR-0022's deferred fields - the nationality and the ID number - that this event's own
    /// selection asks for.
    /// </summary>
    public static IReadOnlyList<AttendeeField> DeferredFieldsAskedFor(Event @event) =>
        @event.RequiredFields
            .Select(required => required.Field)
            .Where(field => field is AttendeeField.Nationality or AttendeeField.IdNumber)
            .ToList();

    /// <summary>
    /// <paramref name="entry"/>, with each of <paramref name="deferredFields"/> it left empty
    /// taken from <paramref name="caller"/>'s profile. Only ever called for the caller's own
    /// entry - see this class's doc comment on why that boundary is the point.
    /// </summary>
    public static AttendeeDetails FillFromProfile(
        AttendeeDetails entry, User caller, IReadOnlyList<AttendeeField> deferredFields) =>
        entry with
        {
            Nationality = entry.Nationality is null && deferredFields.Contains(AttendeeField.Nationality)
                ? caller.Nationality
                : entry.Nationality,
            IdNumber = string.IsNullOrWhiteSpace(entry.IdNumber) && deferredFields.Contains(AttendeeField.IdNumber)
                ? caller.NationalIdNumber
                : entry.IdNumber,
        };
}
