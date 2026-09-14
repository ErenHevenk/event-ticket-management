using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Rules;

public static class TicketRules
{
    /// <summary>Rule 5's replacement (ADR-0306): at most ten tickets per person per event, counting only seats still held.</summary>
    public const int MaxTicketsPerPersonPerEvent = 10;

    /// <summary>
    /// Rule 4: capacity counts seats that are actually held. A cancelled ticket has given
    /// its seat back, so it must not be counted here.
    /// </summary>
    public static bool HasSeatsLeft(int capacity, int activeOrCheckedInTicketCount) =>
        activeOrCheckedInTicketCount < capacity;

    /// <summary>
    /// Rule 4 for a party of more than one: registering several people is all-or-none, so the
    /// question is whether the *whole* party fits, not whether one more seat is free.
    /// </summary>
    public static bool HasSeatsLeftForParty(int capacity, int occupiedSeats, int partySize) =>
        occupiedSeats + partySize <= capacity;

    /// <summary>
    /// Rule 5's replacement. Counting only tickets that still occupy a seat, so handing one
    /// back frees the right to register again - exactly how Rule 5 behaved before it was a
    /// count instead of a unique row.
    /// </summary>
    public static bool IsWithinPersonalCap(int existingActiveForUser, int partySize) =>
        existingActiveForUser + partySize <= MaxTicketsPerPersonPerEvent;

    /// <summary>Statuses that still occupy a seat.</summary>
    public static bool OccupiesSeat(TicketStatus status) =>
        status is TicketStatus.Active or TicketStatus.CheckedIn;

    /// <summary>Rules 6 and 7: only an Active ticket opens the door, and only once.</summary>
    public static bool CanBeCheckedIn(TicketStatus status) => status is TicketStatus.Active;

    /// <summary>A participant can hand back a ticket only before it has been used.</summary>
    public static bool CanBeCancelled(TicketStatus status) => status is TicketStatus.Active;

    /// <summary>
    /// Whether two snapshots describe the same person. An unattributed ticket (no name) does
    /// not match anything - registering for yourself with no attendees typed in still issues
    /// one, and that is not an identity to refuse a second seat against.
    /// </summary>
    public static bool AreTheSameAttendee(
        string? firstNameA,
        string? surnameA,
        DateOnly? dateOfBirthA,
        Gender? genderA,
        Nationality? nationalityA,
        string? idNumberA,
        string? firstNameB,
        string? surnameB,
        DateOnly? dateOfBirthB,
        Gender? genderB,
        Nationality? nationalityB,
        string? idNumberB)
    {
        if (!HasIdentifyingName(firstNameA, surnameA) || !HasIdentifyingName(firstNameB, surnameB))
        {
            return false;
        }

        return SameText(firstNameA, firstNameB)
            && SameText(surnameA, surnameB)
            && dateOfBirthA == dateOfBirthB
            && genderA == genderB
            && nationalityA == nationalityB
            && SameText(idNumberA, idNumberB);
    }

    private static bool HasIdentifyingName(string? firstName, string? surname) =>
        !string.IsNullOrWhiteSpace(firstName) || !string.IsNullOrWhiteSpace(surname);

    private static bool SameText(string? left, string? right) =>
        string.Equals((left ?? string.Empty).Trim(), (right ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);
}
