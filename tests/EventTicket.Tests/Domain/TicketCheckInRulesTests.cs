using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class TicketCheckInRulesTests
{
    [Theory]
    [InlineData(TicketStatus.Active, true)]
    [InlineData(TicketStatus.Cancelled, false)]
    [InlineData(TicketStatus.CheckedIn, false)]
    public void Only_an_active_ticket_can_be_checked_in(TicketStatus status, bool expected) =>
        Assert.Equal(expected, TicketRules.CanBeCheckedIn(status));

    [Theory]
    [InlineData(TicketStatus.Active, true)]
    [InlineData(TicketStatus.CheckedIn, true)]
    [InlineData(TicketStatus.Cancelled, false)]
    public void A_cancelled_ticket_does_not_occupy_a_seat(TicketStatus status, bool expected) =>
        Assert.Equal(expected, TicketRules.OccupiesSeat(status));
}
