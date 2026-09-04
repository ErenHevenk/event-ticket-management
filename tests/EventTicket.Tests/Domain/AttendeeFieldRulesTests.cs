using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

/// <summary>
/// The organizer's selection of attendee details, and what it is allowed to be.
///
/// Normalizing is the whole rule: whatever arrives, the stored set contains the two names,
/// contains nothing twice, and reads in the same order every time.
/// </summary>
public class AttendeeFieldRulesTests
{
    [Fact]
    public void Adds_the_two_names_to_a_set_that_did_not_ask_for_them()
    {
        var normalized = AttendeeFieldRules.Normalize([AttendeeField.Gender]);

        Assert.Equal(
            [AttendeeField.FirstName, AttendeeField.Surname, AttendeeField.Gender],
            normalized);
    }

    [Fact]
    public void An_empty_selection_still_collects_the_two_names()
    {
        Assert.Equal(
            [AttendeeField.FirstName, AttendeeField.Surname],
            AttendeeFieldRules.Normalize([]));
    }

    [Fact]
    public void A_missing_selection_is_the_same_as_an_empty_one()
    {
        Assert.Equal(
            [AttendeeField.FirstName, AttendeeField.Surname],
            AttendeeFieldRules.Normalize(null));
    }

    [Fact]
    public void Asking_for_the_same_field_twice_stores_it_once()
    {
        var normalized = AttendeeFieldRules.Normalize(
            [AttendeeField.Gender, AttendeeField.Gender, AttendeeField.FirstName]);

        Assert.Equal(
            [AttendeeField.FirstName, AttendeeField.Surname, AttendeeField.Gender],
            normalized);
    }

    [Fact]
    public void Returns_the_vocabulary_order_whatever_order_it_was_given()
    {
        var normalized = AttendeeFieldRules.Normalize(
            [AttendeeField.IdNumber, AttendeeField.DateOfBirth, AttendeeField.Nationality]);

        Assert.Equal(
            [
                AttendeeField.FirstName,
                AttendeeField.Surname,
                AttendeeField.DateOfBirth,
                AttendeeField.Nationality,
                AttendeeField.IdNumber
            ],
            normalized);
    }

    [Theory]
    [InlineData(AttendeeField.FirstName, false)]
    [InlineData(AttendeeField.Surname, false)]
    [InlineData(AttendeeField.DateOfBirth, true)]
    [InlineData(AttendeeField.Gender, true)]
    [InlineData(AttendeeField.Nationality, true)]
    [InlineData(AttendeeField.IdNumber, true)]
    public void The_two_names_are_the_only_ones_the_organizer_cannot_untick(
        AttendeeField field,
        bool optional)
    {
        Assert.Equal(optional, AttendeeFieldRules.IsOptional(field));
    }

    [Fact]
    public void The_vocabulary_holds_every_value_of_the_enum()
    {
        // A member added to the enum and forgotten here would never be offered on the form
        // and would sort into no particular place in a stored set.
        Assert.Equal(
            Enum.GetValues<AttendeeField>().OrderBy(field => field),
            AttendeeFieldRules.All.OrderBy(field => field));
    }

    [Fact]
    public void Two_selections_of_the_same_fields_are_the_same_set_whatever_the_order()
    {
        Assert.True(AttendeeFieldRules.SameSet(
            [AttendeeField.Gender, AttendeeField.FirstName],
            [AttendeeField.FirstName, AttendeeField.Gender, AttendeeField.Gender]));
    }

    [Fact]
    public void A_selection_missing_a_field_is_not_the_same_set()
    {
        Assert.False(AttendeeFieldRules.SameSet(
            [AttendeeField.FirstName, AttendeeField.Gender],
            [AttendeeField.FirstName]));
    }
}
