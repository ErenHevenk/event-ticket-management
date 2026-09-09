using EventTicket.Application.Features.Auth;
using EventTicket.Application.Features.Auth.Commands.UpdateCurrentUser;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

/// <summary>
/// What the profile form is allowed to save (#158). The shape rules themselves live in
/// <c>ProfileRules</c> and are tested there; this is about the validator wiring them to the
/// right field with the right code, since the code is the only part a translated screen can
/// use - the messages are English on purpose (ADR-0012).
/// </summary>
public class UpdateCurrentUserCommandValidatorTests
{
    private static UpdateCurrentUserCommandValidator Validator() =>
        new(new FakeClock());

    private static UpdateCurrentUserCommand Command(
        DateOnly? dateOfBirth = null,
        Nationality? nationality = null,
        string? nationalIdNumber = null) =>
        new("Pat Participant", "pat@example.com", dateOfBirth, Gender.PreferNotToSay,
            nationality, nationalIdNumber);

    // --- date of birth -----------------------------------------------------------------

    [Fact]
    public void A_birth_date_before_the_floor_is_refused_and_names_the_field()
    {
        var result = Validator().Validate(Command(dateOfBirth: new DateOnly(1400, 1, 1)));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateCurrentUserCommand.DateOfBirth), error.PropertyName);
        Assert.Equal(ProfileErrorCodes.DateOfBirthImplausible, error.ErrorCode);
    }

    [Fact]
    public void A_birth_date_exactly_on_the_floor_is_accepted()
    {
        var result = Validator().Validate(Command(dateOfBirth: ProfileRules.EarliestDateOfBirth));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void No_birth_date_at_all_is_accepted()
    {
        // The field is deferred, not required - ADR-0022 gates registration on it, not this save.
        Assert.True(Validator().Validate(Command()).IsValid);
    }

    // --- identity number ---------------------------------------------------------------

    [Fact]
    public void An_identity_number_with_no_nationality_is_refused_against_the_nationality_field()
    {
        var result = Validator().Validate(Command(nationalIdNumber: "12345678901"));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);

        // Deliberately reported against Nationality: that is the field the participant has to
        // change, and a message under the number they typed correctly would send them to the
        // wrong box.
        Assert.Equal(nameof(UpdateCurrentUserCommand.Nationality), error.PropertyName);
        Assert.Equal(ProfileErrorCodes.NationalityRequiredForIdentityNumber, error.ErrorCode);
    }

    [Fact]
    public void Letters_in_a_turkish_identity_number_are_refused_with_the_turkish_code()
    {
        var result = Validator().Validate(
            Command(nationality: Nationality.Turkiye, nationalIdNumber: "abcdefg"));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateCurrentUserCommand.NationalIdNumber), error.PropertyName);
        Assert.Equal(ProfileErrorCodes.TurkishIdentityNumberFormat, error.ErrorCode);
    }

    [Fact]
    public void A_short_passport_number_is_refused_with_the_passport_code()
    {
        var result = Validator().Validate(
            Command(nationality: Nationality.France, nationalIdNumber: "AB123"));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(UpdateCurrentUserCommand.NationalIdNumber), error.PropertyName);
        Assert.Equal(ProfileErrorCodes.PassportNumberFormat, error.ErrorCode);
    }

    [Fact]
    public void The_two_identity_number_rules_never_both_fire()
    {
        // They are mutually exclusive by their When clauses. If that ever stops being true the
        // screen would show two contradictory messages under one field.
        foreach (var nationality in Enum.GetValues<Nationality>())
        {
            var result = Validator().Validate(
                Command(nationality: nationality, nationalIdNumber: "!"));

            Assert.Single(result.Errors);
        }
    }

    [Theory]
    [InlineData(Nationality.Turkiye, "12345678901")]
    [InlineData(Nationality.France, "AB1234")]
    [InlineData(Nationality.Other, "X1234567")]
    public void A_well_shaped_identity_number_is_accepted(Nationality nationality, string identityNumber)
    {
        Assert.True(Validator().Validate(
            Command(nationality: nationality, nationalIdNumber: identityNumber)).IsValid);
    }

    [Fact]
    public void Surrounding_whitespace_is_judged_the_way_the_handler_stores_it()
    {
        // UpdateCurrentUserCommandHandler trims before writing, so validating the untrimmed
        // string would refuse a number that would have been stored perfectly well.
        Assert.True(Validator().Validate(
            Command(nationality: Nationality.Turkiye, nationalIdNumber: "  12345678901  ")).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_identity_number_is_accepted_and_asks_for_no_nationality(string? identityNumber)
    {
        // Blank means "leave the stored number alone", so there is nothing to check and no
        // reason to start demanding a nationality from somebody who is editing their name.
        Assert.True(Validator().Validate(Command(nationalIdNumber: identityNumber)).IsValid);
    }
}
