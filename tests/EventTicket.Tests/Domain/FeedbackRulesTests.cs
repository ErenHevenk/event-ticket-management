using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using Xunit;

namespace EventTicket.Tests.Domain;

public class FeedbackRulesTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(5, true)]
    [InlineData(0, false)]
    [InlineData(6, false)]
    [InlineData(-1, false)]
    public void Rating_is_accepted_only_between_one_and_five(int rating, bool expected) =>
        Assert.Equal(expected, FeedbackRules.IsRatingInRange(rating));

    [Theory]
    [InlineData(EventStatus.Completed, true)]
    [InlineData(EventStatus.Draft, false)]
    [InlineData(EventStatus.Published, false)]
    [InlineData(EventStatus.RegistrationClosed, false)]
    [InlineData(EventStatus.Cancelled, false)]
    public void Only_a_completed_event_can_be_reviewed(EventStatus status, bool expected) =>
        Assert.Equal(expected, FeedbackRules.IsEventReviewable(status));

    [Theory]
    [InlineData(TicketStatus.Active, true)]
    [InlineData(TicketStatus.CheckedIn, true)]
    [InlineData(TicketStatus.Cancelled, false)]
    public void A_cancelled_ticket_does_not_earn_a_review(TicketStatus status, bool expected) =>
        Assert.Equal(expected, FeedbackRules.HasAttendingTicket(status));

    [Fact]
    public void Someone_who_never_registered_cannot_review()
    {
        // No ticket at all, which is the case the nullable status stands for.
        Assert.False(FeedbackRules.HasAttendingTicket(null));
    }

    [Fact]
    public void All_three_conditions_must_hold_together()
    {
        Assert.True(FeedbackRules.CanSubmit(
            EventStatus.Completed, TicketStatus.CheckedIn, alreadySubmitted: false));

        Assert.False(FeedbackRules.CanSubmit(
            EventStatus.Published, TicketStatus.CheckedIn, alreadySubmitted: false));

        Assert.False(FeedbackRules.CanSubmit(
            EventStatus.Completed, TicketStatus.Cancelled, alreadySubmitted: false));

        Assert.False(FeedbackRules.CanSubmit(
            EventStatus.Completed, TicketStatus.CheckedIn, alreadySubmitted: true));
    }
}
