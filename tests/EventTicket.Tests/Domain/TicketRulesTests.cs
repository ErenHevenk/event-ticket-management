using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class TicketRulesTests
{
    [Theory]
    [InlineData(100, 99, true)]
    [InlineData(100, 100, false)]
    [InlineData(100, 101, false)]
    [InlineData(1, 0, true)]
    public void A_seat_is_left_only_while_the_held_count_is_below_capacity(
        int capacity, int occupied, bool expected) =>
        Assert.Equal(expected, TicketRules.HasSeatsLeft(capacity, occupied));

    // Both of the party rules below are `<=` against a total, and every handler test that
    // exercised them sat one past the limit - where `<=` and `<` agree and neither mutation
    // shows. The cases that matter are the ones landing exactly *on* it.
    [Theory]
    [InlineData(5, 2, 3, true)]   // exactly fills the event - the case `<` would refuse
    [InlineData(5, 2, 4, false)]  // one over
    [InlineData(5, 0, 5, true)]   // the whole event in one party
    [InlineData(5, 5, 1, false)]  // already full
    [InlineData(1, 0, 1, true)]   // the last seat, party of one
    public void A_party_fits_only_while_it_does_not_pass_capacity(
        int capacity, int occupied, int partySize, bool expected) =>
        Assert.Equal(expected, TicketRules.HasSeatsLeftForParty(capacity, occupied, partySize));

    [Theory]
    [InlineData(9, 1, true)]    // lands exactly on ten - the case `<` would refuse
    [InlineData(7, 3, true)]    // and again, arriving as a party
    [InlineData(0, 10, true)]   // ten in one go, from nothing
    [InlineData(10, 1, false)]  // already at the cap
    [InlineData(8, 3, false)]   // one past it
    public void A_participant_may_hold_up_to_ten_tickets_for_one_event(
        int existingActiveForUser, int partySize, bool expected) =>
        Assert.Equal(expected, TicketRules.IsWithinPersonalCap(existingActiveForUser, partySize));

    [Fact]
    public void The_personal_cap_is_ten() =>
        Assert.Equal(10, TicketRules.MaxTicketsPerPersonPerEvent);

    [Theory]
    [InlineData(TicketStatus.Active, true)]
    [InlineData(TicketStatus.CheckedIn, true)]
    [InlineData(TicketStatus.Cancelled, false)]
    public void Only_a_cancelled_ticket_gives_its_seat_back(TicketStatus status, bool expected) =>
        Assert.Equal(expected, TicketRules.OccupiesSeat(status));

    [Theory]
    [InlineData(TicketStatus.Active, true)]
    [InlineData(TicketStatus.CheckedIn, false)]
    [InlineData(TicketStatus.Cancelled, false)]
    public void Only_an_active_ticket_can_be_checked_in(TicketStatus status, bool expected) =>
        Assert.Equal(expected, TicketRules.CanBeCheckedIn(status));

    [Theory]
    [InlineData(TicketStatus.Active, true)]
    [InlineData(TicketStatus.CheckedIn, false)]
    [InlineData(TicketStatus.Cancelled, false)]
    public void Only_an_active_ticket_can_be_cancelled(TicketStatus status, bool expected) =>
        Assert.Equal(expected, TicketRules.CanBeCancelled(status));

    [Fact]
    public void Two_named_attendees_with_the_same_details_are_the_same_person() =>
        Assert.True(TicketRules.AreTheSameAttendee(
            "Pat", "Participant", new DateOnly(1995, 6, 1), Gender.Female, Nationality.Turkiye, "12345678901",
            "pat", "participant", new DateOnly(1995, 6, 1), Gender.Female, Nationality.Turkiye, "12345678901"));

    [Fact]
    public void A_different_surname_is_a_different_person() =>
        Assert.False(TicketRules.AreTheSameAttendee(
            "Pat", "Participant", null, null, null, null,
            "Pat", "Other", null, null, null, null));

    [Fact]
    public void An_unattributed_ticket_does_not_match_anybody() =>
        Assert.False(TicketRules.AreTheSameAttendee(
            null, null, null, null, null, null,
            "Pat", "Participant", null, null, null, null));
}
