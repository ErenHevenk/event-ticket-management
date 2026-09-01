using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class VenueRulesTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(250, true)]
    [InlineData(0, false)]
    [InlineData(-40, false)]
    public void A_venue_has_at_least_one_seat(int capacity, bool expected) =>
        Assert.Equal(expected, VenueRules.IsCapacityValid(capacity));

    [Theory]
    [InlineData(250, 100, true)]   // plenty of room left
    [InlineData(100, 100, true)]   // exactly the event that is standing there
    [InlineData(99, 100, false)]   // one seat short of it
    [InlineData(1, 0, true)]       // nothing scheduled, so nothing to strand
    public void A_venue_cannot_shrink_below_the_event_already_standing_in_it(
        int newCapacity,
        int largestScheduledEventCapacity,
        bool expected) =>
        Assert.Equal(
            expected,
            VenueRules.CanResizeTo(newCapacity, largestScheduledEventCapacity));

    [Fact]
    public void Growing_a_venue_is_always_allowed()
    {
        Assert.True(VenueRules.CanResizeTo(newCapacity: 500, largestScheduledEventCapacity: 250));
    }
}
