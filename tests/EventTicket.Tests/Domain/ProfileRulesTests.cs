using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class ProfileRulesTests
{
    [Fact]
    public void A_profile_with_date_of_birth_and_gender_is_complete()
    {
        var user = CompleteUser();

        Assert.True(ProfileRules.IsComplete(user));
    }

    [Fact]
    public void A_profile_with_neither_nationality_nor_an_id_number_is_still_complete()
    {
        // ADR-0022: those two are deferred to whichever event actually asks for them, checked
        // against the submitted AttendeeDetails in RegisterForEventCommandHandler rather than
        // read here at all.
        var user = CompleteUser();
        user.Nationality = null;
        user.NationalIdNumber = null;

        Assert.True(ProfileRules.IsComplete(user));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Missing_either_date_of_birth_or_gender_leaves_it_incomplete(
        bool missingDateOfBirth, bool missingGender)
    {
        var user = CompleteUser();

        if (missingDateOfBirth) user.DateOfBirth = null;
        if (missingGender) user.Gender = null;

        Assert.False(ProfileRules.IsComplete(user));
    }

    [Fact]
    public void A_brand_new_profile_with_nothing_set_is_incomplete()
    {
        var user = new User
        {
            Name = "New Participant",
            Email = "new@example.com",
            PasswordHash = "hash",
            CreatedDate = DateTimeOffset.UtcNow,
        };

        Assert.False(ProfileRules.IsComplete(user));
    }

    [Fact]
    public void A_birth_date_exactly_the_minimum_age_today_is_plausible()
    {
        var today = new DateOnly(2026, 9, 7);
        var dateOfBirth = today.AddYears(-ProfileRules.MinimumAge);

        Assert.True(ProfileRules.IsPlausibleDateOfBirth(dateOfBirth, today));
    }

    [Fact]
    public void A_birth_date_one_day_short_of_the_minimum_age_is_not_plausible()
    {
        var today = new DateOnly(2026, 9, 7);
        var dateOfBirth = today.AddYears(-ProfileRules.MinimumAge).AddDays(1);

        Assert.False(ProfileRules.IsPlausibleDateOfBirth(dateOfBirth, today));
    }

    [Fact]
    public void A_birth_date_in_the_future_is_not_plausible()
    {
        var today = new DateOnly(2026, 9, 7);

        Assert.False(ProfileRules.IsPlausibleDateOfBirth(today.AddDays(1), today));
    }

    // --- the 1900 floor (#158) ---------------------------------------------------------
    //
    // The equality case is the one that matters and it is why these are two tests rather than
    // a Theory: a floor written `<` instead of `<=` refuses the boundary itself and passes
    // every test that only ever asks about a value either side of it.

    [Fact]
    public void A_birth_date_exactly_on_the_earliest_allowed_day_is_plausible()
    {
        var today = new DateOnly(2026, 9, 7);

        Assert.True(ProfileRules.IsPlausibleDateOfBirth(ProfileRules.EarliestDateOfBirth, today));
    }

    [Fact]
    public void A_birth_date_one_day_before_the_earliest_allowed_day_is_not_plausible()
    {
        var today = new DateOnly(2026, 9, 7);

        Assert.False(ProfileRules.IsPlausibleDateOfBirth(
            ProfileRules.EarliestDateOfBirth.AddDays(-1), today));
    }

    [Fact]
    public void The_year_1400_the_lead_typed_is_not_plausible()
    {
        var today = new DateOnly(2026, 9, 7);

        Assert.False(ProfileRules.IsPlausibleDateOfBirth(new DateOnly(1400, 1, 1), today));
    }

    // --- identity number shape (#158) --------------------------------------------------

    [Theory]
    [InlineData("12345678901")]
    [InlineData("00000000000")]
    public void A_turkish_identity_number_of_eleven_digits_is_plausible(string identityNumber)
    {
        Assert.True(ProfileRules.IsPlausibleIdentityNumber(identityNumber, Nationality.Turkiye));
    }

    [Theory]
    [InlineData("abcdefg")]              // the issue's own example
    [InlineData("1234567890")]           // ten - one short of the length
    [InlineData("123456789012")]         // twelve - one over
    [InlineData("1234567890a")]          // eleven characters, one of them a letter
    [InlineData("1234567890ı")]          // and the tr-TR dotless one, which IsAsciiDigit refuses
    [InlineData("1")]
    public void Anything_but_eleven_digits_is_refused_for_a_turkish_number(string identityNumber)
    {
        Assert.False(ProfileRules.IsPlausibleIdentityNumber(identityNumber, Nationality.Turkiye));
    }

    [Theory]
    [InlineData("AB1234")]               // exactly the minimum length
    [InlineData("A1234567890123456789")] // exactly the maximum
    [InlineData("123456")]
    public void A_passport_number_within_the_length_bounds_is_plausible(string identityNumber)
    {
        Assert.True(ProfileRules.IsPlausibleIdentityNumber(identityNumber, Nationality.France));
    }

    [Theory]
    [InlineData("AB123")]                 // one short of the minimum
    [InlineData("A12345678901234567890")] // one over the maximum
    [InlineData("AB-123456")]             // punctuation is not a letter or a digit
    [InlineData("AB 123456")]
    public void A_passport_number_outside_the_bounds_or_carrying_punctuation_is_refused(string identityNumber)
    {
        Assert.False(ProfileRules.IsPlausibleIdentityNumber(identityNumber, Nationality.France));
    }

    [Fact]
    public void The_same_string_can_be_a_valid_passport_and_an_invalid_turkish_number()
    {
        // Why the rule is keyed on nationality at all: there is no single expression that
        // refuses this for a Turkish number and allows it for a French one.
        const string identityNumber = "AB1234";

        Assert.True(ProfileRules.IsPlausibleIdentityNumber(identityNumber, Nationality.France));
        Assert.False(ProfileRules.IsPlausibleIdentityNumber(identityNumber, Nationality.Turkiye));
    }

    private static User CompleteUser() => new()
    {
        Name = "Pat Participant",
        Email = "participant@example.com",
        PasswordHash = "hash",
        CreatedDate = DateTimeOffset.UtcNow,
        DateOfBirth = new DateOnly(1995, 6, 1),
        Gender = Gender.PreferNotToSay,
        Nationality = Nationality.Turkiye,
        NationalIdNumber = "12345678901",
    };
}
