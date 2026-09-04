using EventTicket.Domain.Enums;

namespace EventTicket.Domain.Rules;

/// <summary>
/// What an organizer's selection of attendee details is allowed to be.
///
/// Pure, like <see cref="EventRules"/>, so the answer is the same in the validator, in the
/// two handlers and in a test that never opens a database.
/// </summary>
public static class AttendeeFieldRules
{
    /// <summary>
    /// The vocabulary in the order it is offered and stored, so a set reads the same way
    /// everywhere it is shown rather than in whatever order it arrived.
    /// </summary>
    public static readonly IReadOnlyList<AttendeeField> All =
    [
        AttendeeField.FirstName,
        AttendeeField.Surname,
        AttendeeField.DateOfBirth,
        AttendeeField.Gender,
        AttendeeField.Nationality,
        AttendeeField.IdNumber
    ];

    /// <summary>
    /// The two details every event collects, whatever the organizer ticked.
    ///
    /// They are in the vocabulary rather than outside it so that the modules downstream read
    /// one list and collect exactly it, instead of reading the list and then remembering a
    /// pair of names nobody wrote down. But they are not really optional, for a reason the
    /// friend-registration half makes plain: a ticket bought for somebody else has no profile
    /// to take a name from, and a ticket with nobody's name on it is of no use at the door.
    ///
    /// <see cref="Normalize"/> is what makes that true, and it adds them rather than refusing
    /// a set without them - a client that sends four fields gets six back and nothing fails.
    /// </summary>
    public static readonly IReadOnlySet<AttendeeField> AlwaysCollected =
        new HashSet<AttendeeField> { AttendeeField.FirstName, AttendeeField.Surname };

    /// <summary>Whether the organizer may untick this one.</summary>
    public static bool IsOptional(AttendeeField field) => !AlwaysCollected.Contains(field);

    /// <summary>
    /// The set as it will be stored: the ones asked for, plus the ones always collected,
    /// deduplicated and in vocabulary order.
    /// </summary>
    public static IReadOnlyList<AttendeeField> Normalize(IEnumerable<AttendeeField>? requested)
    {
        var asked = requested is null ? [] : new HashSet<AttendeeField>(requested);
        asked.UnionWith(AlwaysCollected);

        return [.. All.Where(asked.Contains)];
    }

    /// <summary>
    /// Whether two selections are the same set, order and duplicates ignored. Used to tell a
    /// re-sent unchanged set apart from an attempt to change a fixed one.
    /// </summary>
    public static bool SameSet(IEnumerable<AttendeeField> left, IEnumerable<AttendeeField> right) =>
        new HashSet<AttendeeField>(left).SetEquals(right);
}
