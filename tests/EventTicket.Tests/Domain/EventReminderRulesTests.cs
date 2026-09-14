using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class EventReminderRulesTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 8, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lead = EventReminderRules.DefaultLeadTime;

    [Fact]
    public void The_agreed_lead_time_is_a_day() =>
        Assert.Equal(TimeSpan.FromHours(24), EventReminderRules.DefaultLeadTime);

    [Theory]
    [InlineData(EventStatus.Published, true)]
    [InlineData(EventStatus.RegistrationClosed, true)]
    [InlineData(EventStatus.Draft, false)]
    [InlineData(EventStatus.PendingApproval, false)]
    [InlineData(EventStatus.Cancelled, false)]
    [InlineData(EventStatus.Completed, false)]
    public void Only_an_event_that_is_still_going_ahead_is_reminded(EventStatus status, bool expected) =>
        Assert.Equal(expected, EventReminderRules.IsDue(status, Start, Start.AddHours(-2), Lead));

    [Fact]
    public void Not_due_before_the_window_opens() =>
        Assert.False(EventReminderRules.IsDue(
            EventStatus.Published, Start, Start - Lead - TimeSpan.FromTicks(1), Lead));

    [Fact]
    public void Due_the_moment_the_window_opens() =>
        Assert.True(EventReminderRules.IsDue(EventStatus.Published, Start, Start - Lead, Lead));

    [Fact]
    public void Still_due_just_before_the_start_so_a_late_buyer_is_not_skipped() =>
        Assert.True(EventReminderRules.IsDue(
            EventStatus.Published, Start, Start - TimeSpan.FromMinutes(1), Lead));

    [Fact]
    public void Not_due_once_the_event_has_started()
    {
        Assert.False(EventReminderRules.IsDue(EventStatus.Published, Start, Start, Lead));
        Assert.False(EventReminderRules.IsDue(EventStatus.Published, Start, Start.AddHours(1), Lead));
    }

    [Fact]
    public void The_window_follows_a_configured_lead_time()
    {
        var sixHours = TimeSpan.FromHours(6);

        Assert.False(EventReminderRules.IsDue(EventStatus.Published, Start, Start.AddHours(-7), sixHours));
        Assert.True(EventReminderRules.IsDue(EventStatus.Published, Start, Start.AddHours(-5), sixHours));
    }
}
