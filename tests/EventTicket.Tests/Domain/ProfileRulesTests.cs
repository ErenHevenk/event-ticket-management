using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class ProfileRulesTests
{
    [Fact]
    public void A_profile_with_all_four_fields_is_complete()
    {
        var user = CompleteUser();

        Assert.True(ProfileRules.IsComplete(user));
    }

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void Missing_any_one_of_the_four_leaves_it_incomplete(
        bool missingDateOfBirth, bool missingGender, bool missingNationality, bool missingIdNumber)
    {
        var user = CompleteUser();

        if (missingDateOfBirth) user.DateOfBirth = null;
        if (missingGender) user.Gender = null;
        if (missingNationality) user.Nationality = null;
        if (missingIdNumber) user.NationalIdNumber = null;

        Assert.False(ProfileRules.IsComplete(user));
    }

    [Fact]
    public void A_national_id_number_that_is_only_whitespace_does_not_count()
    {
        var user = CompleteUser();
        user.NationalIdNumber = "   ";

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
