using EventTicket.Domain.Entities;

namespace EventTicket.Domain.Rules;

/// <summary>
/// Whether a profile is complete enough to register for anything, themselves or a friend.
/// Pure, like <see cref="AttendeeFieldRules"/>, so the answer is the same in the handler that
/// gates registration and in a test that never opens a database.
/// </summary>
public static class ProfileRules
{
    /// <summary>Youngest a profile's date of birth may claim, so a typo is refused rather than stored.</summary>
    public const int MinimumAge = 13;

    /// <summary>All four are read together deliberately - see ADR-0104 for why partial credit is not offered.</summary>
    public static bool IsComplete(User user) =>
        user.DateOfBirth is not null
        && user.Gender is not null
        && user.Nationality is not null
        && !string.IsNullOrWhiteSpace(user.NationalIdNumber);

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
