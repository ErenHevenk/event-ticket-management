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
}
