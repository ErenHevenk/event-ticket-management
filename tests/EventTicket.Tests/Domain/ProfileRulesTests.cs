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
