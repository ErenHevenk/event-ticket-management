using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>
/// The caller's own entry, filled from the caller's own profile - for the deferred fields the
/// event asked for, and nothing else (#155).
///
/// #156 did this for registration's one unattributed entry, the only case where "the entry
/// the caller did not send" and "the caller" are known to be the same person. Checkout never
/// has such an entry: its line validator holds every line to at least one attendee, and every
/// one of them is sent. So a participant whose profile already held an ID number was still
/// told, at checkout, to go and add it - and could not have it filled on the screen either,
/// because <c>GET /api/auth/me</c> only ever answers with a mask (ADR-0104). Only the server
/// holds the number, so only the server can fill it.
///
/// The caller now says which entry is theirs with <see cref="AttendeeDetails.ForSelf"/>, and
/// both callers - registration and checkout - fill through this one place.
///
/// Three boundaries, each of them load-bearing:
///
/// <list type="bullet">
/// <item>Only an entry marked <c>ForSelf</c>. An unmarked entry may be a friend, who has no
/// profile to read - which is why #78 exists - and borrowing the caller's identity for
/// somebody else's ticket is the mistake #156 made impossible. It stays impossible.</item>
/// <item>Only the fields this event asked for (ADR-0019 §5). Copying the profile wholesale
/// would put an identity number on a ticket for an event that never asked.</item>
/// <item>Only where the entry left the field blank. A value the caller typed - a passport
/// rather than the national ID on the profile, say - is what they meant, and is kept.</item>
/// </list>
///
/// The deferred fields are the two #75 lets a profile go without (nationality and the ID
/// number). Name, date of birth and gender are not filled here: the gate (ADR-0104) already
/// requires the last two on the profile, the checkout screen fills all three itself from
/// <c>GET /api/auth/me</c>, and a name still falls back at read time through
/// <see cref="AttendeeNaming.Resolve"/>.
/// </summary>
internal static class SelfAttendee
{
    public static IReadOnlyList<AttendeeDetails> FillFromProfile(
        IReadOnlyList<AttendeeDetails> attendees, User caller, Event @event)
    {
        var asked = @event.RequiredFields.Select(required => required.Field).ToHashSet();

        var askedForNationality = asked.Contains(AttendeeField.Nationality);
        var askedForIdNumber = asked.Contains(AttendeeField.IdNumber);

        if (!askedForNationality && !askedForIdNumber)
        {
            return attendees;
        }

        return [.. attendees.Select(attendee => attendee.ForSelf
            ? attendee with
            {
                Nationality = askedForNationality
                    ? attendee.Nationality ?? caller.Nationality
                    : attendee.Nationality,
                IdNumber = askedForIdNumber && string.IsNullOrWhiteSpace(attendee.IdNumber)
                    ? caller.NationalIdNumber
                    : attendee.IdNumber,
            }
            : attendee)];
    }
}
