using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class WaitlistRulesTests
{
    [Theory]
    [InlineData(100, 99, false)]
    [InlineData(100, 100, true)]
    [InlineData(100, 101, true)]
    [InlineData(1, 0, false)]
    public void An_event_is_full_only_once_occupied_seats_reach_capacity(
        int capacity, int occupied, bool expected) =>
        Assert.Equal(expected, WaitlistRules.IsFull(capacity, occupied));
}
