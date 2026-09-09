using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;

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
    /// Earliest a date of birth may claim. A typo guard in exactly the same spirit as
    /// <see cref="MinimumAge"/> - it is not a claim about how long anybody lives, it is what
    /// stops <c>1400-01-01</c> being stored because a year field was typed into wrong (#158).
    /// </summary>
    public static readonly DateOnly EarliestDateOfBirth = new(1900, 1, 1);

    /// <summary>Digits in a TC kimlik number.</summary>
    public const int TurkishIdentityNumberLength = 11;

    /// <summary>Shortest a passport number may be.</summary>
    public const int PassportNumberMinimumLength = 6;

    /// <summary>Longest a passport number may be. The column is <c>varchar(50)</c>, so this is the binding limit.</summary>
    public const int PassportNumberMaximumLength = 20;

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
    /// A date of birth that puts the person at least <see cref="MinimumAge"/> today, is not
    /// in the future, and is no earlier than <see cref="EarliestDateOfBirth"/>.
    /// <paramref name="today"/> is passed in rather than read from the clock so the same check
    /// runs the same way in a test.
    /// </summary>
    public static bool IsPlausibleDateOfBirth(DateOnly dateOfBirth, DateOnly today)
    {
        if (dateOfBirth > today || dateOfBirth < EarliestDateOfBirth)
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

    /// <summary>
    /// Whether <paramref name="identityNumber"/> has the shape the field ADR-0019 §5 calls
    /// "TC kimlik <em>or</em> passport number" can actually take, given whose it is.
    ///
    /// <para><b>Shape only, and deliberately.</b> A TC kimlik number carries a checksum that
    /// would catch a transposed pair of digits, and this does not check it. Verifying an
    /// identity number implies we can say whether a person is real, which nothing here can do
    /// or should claim - the rule exists so <c>abcdefg</c> is not stored as somebody's identity
    /// document (#158), the same reason <see cref="EarliestDateOfBirth"/> exists.</para>
    ///
    /// <para><b>Keyed on nationality</b> because the two formats do not overlap and there is no
    /// single expression that refuses letters for a Turkish number while allowing them for a
    /// French passport. This is the only reason the profile form asks for the two together.</para>
    ///
    /// Compared with <see cref="char.IsAsciiDigit"/> and
    /// <see cref="char.IsAsciiLetterOrDigit"/> rather than with a culture-sensitive check: on
    /// this project's <c>tr-TR</c> machines the Turkish dotless <c>ı</c> is a letter, and a
    /// passport number is not written in one (ADR-0012 pins the same concern for messages).
    /// </summary>
    public static bool IsPlausibleIdentityNumber(string identityNumber, Nationality nationality)
    {
        if (nationality == Nationality.Turkiye)
        {
            return identityNumber.Length == TurkishIdentityNumberLength
                && identityNumber.All(char.IsAsciiDigit);
        }

        return identityNumber.Length >= PassportNumberMinimumLength
            && identityNumber.Length <= PassportNumberMaximumLength
            && identityNumber.All(char.IsAsciiLetterOrDigit);
    }
}
