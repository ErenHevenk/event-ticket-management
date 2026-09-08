using EventTicket.Domain.Entities;

namespace EventTicket.Domain.Rules;

/// <summary>
/// Whether an account is complete enough to register for anything, themselves or a friend.
/// Pure, like <see cref="AttendeeFieldRules"/>, so the answer is the same in the handler that
/// gates registration and in a test that never opens a database.
/// </summary>
public static class ProfileRules
{
    /// <summary>Youngest a profile's date of birth may claim, so a typo is refused rather than stored.</summary>
    public const int MinimumAge = 13;

    /// <summary>
    /// Date of birth and gender only - the two attendee details every event collects, so they
    /// are asked for once on the account rather than at every registration.
    ///
    /// Nationality and the national ID number are **not** read here since ADR-0022: ADR-0019
    /// §5 and #75 both say they may be deferred until an event that actually asks for them,
    /// and the original four-together reading of this method violated that for every event
    /// with a smaller field selection, or none at all. Now that registering collects a fresh
    /// <c>AttendeeDetails</c> per attendee (#78) rather than only ever reading the caller's own
    /// stored profile, those two are checked there instead - see
    /// <c>RegisterForEventCommandHandler</c> - against whichever event is actually being
    /// registered for, not against the account in general.
    /// </summary>
    public static bool IsComplete(User user) =>
        user.DateOfBirth is not null
        && user.Gender is not null;

    /// <summary>
    /// A date of birth that puts the person at least <see cref="MinimumAge"/> today, and not
    /// in the future. <paramref name="today"/> is passed in rather than read from the clock
    /// so the same check runs the same way in a test.
    /// </summary>
    public static bool IsPlausibleDateOfBirth(DateOnly dateOfBirth, DateOnly today)
    {
        if (dateOfBirth > today)
        {
            return false;
        }

        var age = today.Year - dateOfBirth.Year;
        if (dateOfBirth > today.AddYears(-age))
        {
            age--;
        }

        return age >= MinimumAge;
    }
}
