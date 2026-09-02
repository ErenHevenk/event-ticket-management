using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class EventCheckInRulesTests
{
    [Theory]
    [InlineData(EventStatus.Published, true)]
    [InlineData(EventStatus.RegistrationClosed, true)]
    [InlineData(EventStatus.Completed, true)]
    [InlineData(EventStatus.Draft, false)]
    [InlineData(EventStatus.Cancelled, false)]
    public void The_door_opens_only_for_an_event_that_is_on(EventStatus status, bool expected) =>
        Assert.Equal(expected, EventRules.AllowsCheckIn(status));
}
