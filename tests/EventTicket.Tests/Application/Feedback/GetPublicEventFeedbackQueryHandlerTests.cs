using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Feedback.Dtos;
using EventTicket.Application.Features.Feedback.Queries.GetPublicEventFeedback;
using EventTicket.Domain.Enums;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Feedback;

/// <summary>
/// The read the event page ends with. Everything here is about what a stranger may see:
/// which events answer at all, which reviews are listed, and what a listed one carries.
/// </summary>
public class GetPublicEventFeedbackQueryHandlerTests
{
    [Fact]
    public async Task Lets_a_signed_out_visitor_read_the_reviews_newest_first()
    {
        using var fixture = EventFixture.Completed();
        var pat = fixture.AddParticipant("Pat Participant");
        var robin = fixture.AddParticipant("Robin Participant");

        fixture.AddFeedback(pat, 5, "Wrote this first.", EventFixture.Now.AddHours(-2));
        fixture.AddFeedback(robin, 4, "Wrote this second.", EventFixture.Now);

        var result = await Handler(fixture, Anonymous)
            .Handle(new GetPublicEventFeedbackQuery(fixture.EventId), CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(4.5, result.AverageRating);
        Assert.Collection(
            result.Comments.Items,
            first =>
            {
                Assert.Equal("Wrote this second.", first.Comment);
                Assert.Equal("Robin Participant", first.AuthorName);
            },
            second =>
            {
                Assert.Equal("Wrote this first.", second.Comment);
                Assert.Equal("Pat Participant", second.AuthorName);
            });
    }

    [Fact]
    public void Carries_no_user_id_on_the_public_shape()
    {
        // The decision this endpoint exists to hold (ADR-0509). The organizer's FeedbackDto
        // carries UserId and should; a shape a stranger can read must not, and the way that
        // stops being true is somebody adding a field, not somebody changing a handler.
        var fields = typeof(PublicFeedbackDto)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        Assert.DoesNotContain("UserId", fields);
        // The control: the same reflection, on the name that is deliberately there.
        Assert.Contains("AuthorName", fields);
    }

    [Fact]
    public async Task Counts_a_rating_with_no_comment_but_does_not_list_it()
    {
        using var fixture = EventFixture.Completed();
        var pat = fixture.AddParticipant("Pat Participant");
        var robin = fixture.AddParticipant("Robin Participant");

        fixture.AddFeedback(pat, 2, comment: null);
        fixture.AddFeedback(robin, 4, "Said something as well as rating it.");

        var result = await Handler(fixture, Anonymous)
            .Handle(new GetPublicEventFeedbackQuery(fixture.EventId), CancellationToken.None);

        // Both ratings are in the average and the distribution.
        Assert.Equal(2, result.TotalCount);
        Assert.Equal(3d, result.AverageRating);
        Assert.Equal(1, result.RatingDistribution[2]);
        Assert.Equal(1, result.RatingDistribution[4]);

        // Only the one with a sentence is a card on the page.
        Assert.Equal(1, result.Comments.TotalCount);
        Assert.Equal(
            ["Said something as well as rating it."],
            result.Comments.Items.Select(item => item.Comment));
    }

    [Fact]
    public async Task Reports_zero_as_zero_rather_than_failing_or_answering_null()
    {
        using var fixture = EventFixture.Completed();

        var result = await Handler(fixture, Anonymous)
            .Handle(new GetPublicEventFeedbackQuery(fixture.EventId), CancellationToken.None);

        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0d, result.AverageRating);
        Assert.Empty(result.Comments.Items);
        Assert.Equal(0, result.Comments.TotalCount);
        // The distribution keeps its shape at zero, so a chart does not collapse.
        Assert.Equal([1, 2, 3, 4, 5], result.RatingDistribution.Keys.Order());
        Assert.All(result.RatingDistribution.Values, count => Assert.Equal(0, count));
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.PendingApproval)]
    public async Task Answers_an_unapproved_event_as_not_found_to_everybody_who_cannot_manage_it(
        EventStatus status)
    {
        using var fixture = EventFixture.WithStatus(status);
        var pat = fixture.AddParticipant("Pat Participant");
        fixture.AddFeedback(pat, 5, "On an event nobody has approved.");

        // Rule 1. A stranger gets the code an unknown id gets - the two differing is what
        // would confirm the draft exists.
        foreach (var caller in new[]
                 {
                     Anonymous,
                     new FakeCurrentUser(pat, UserRole.Participant),
                     fixture.AsOtherOrganizer()
                 })
        {
            await Assert.ThrowsAsync<NotFoundException>(() =>
                Handler(fixture, caller)
                    .Handle(new GetPublicEventFeedbackQuery(fixture.EventId), CancellationToken.None));
        }
    }

    [Fact]
    public async Task Lets_the_organizer_and_an_admin_read_their_own_unapproved_event()
    {
        using var fixture = EventFixture.WithStatus(EventStatus.Draft);
        var pat = fixture.AddParticipant("Pat Participant");
        fixture.AddFeedback(pat, 5, "On an event nobody has approved.");

        // The control for the test above: the refusal is about who is asking, not about the
        // read being broken for a draft.
        foreach (var caller in new[] { fixture.AsOrganizer(), fixture.AsAdmin() })
        {
            var result = await Handler(fixture, caller)
                .Handle(new GetPublicEventFeedbackQuery(fixture.EventId), CancellationToken.None);

            Assert.Equal(1, result.Comments.TotalCount);
        }
    }

    [Fact]
    public async Task Pages_through_the_comments()
    {
        using var fixture = EventFixture.Completed();

        for (var index = 0; index < 5; index++)
        {
            var participant = fixture.AddParticipant($"Participant {index}");
            fixture.AddFeedback(participant, 5, $"Comment {index}", EventFixture.Now.AddMinutes(-index));
        }

        var handler = Handler(fixture, Anonymous);

        var firstPage = await handler.Handle(
            new GetPublicEventFeedbackQuery(fixture.EventId, Page: 1, PageSize: 2),
            CancellationToken.None);

        Assert.Equal(5, firstPage.Comments.TotalCount);
        Assert.Equal(3, firstPage.Comments.TotalPages);
        Assert.False(firstPage.Comments.HasPrevious);
        Assert.True(firstPage.Comments.HasNext);
        Assert.Equal(["Comment 0", "Comment 1"], firstPage.Comments.Items.Select(item => item.Comment));

        var lastPage = await handler.Handle(
            new GetPublicEventFeedbackQuery(fixture.EventId, Page: 3, PageSize: 2),
            CancellationToken.None);

        Assert.True(lastPage.Comments.HasPrevious);
        Assert.False(lastPage.Comments.HasNext);
        Assert.Equal(["Comment 4"], lastPage.Comments.Items.Select(item => item.Comment));

        // The numbers over every rating do not page - they are the whole event's, on every page.
        Assert.Equal(5, lastPage.TotalCount);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        using var fixture = EventFixture.Completed();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Handler(fixture, Anonymous)
                .Handle(new GetPublicEventFeedbackQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    private static FakeCurrentUser Anonymous => new(null, null);

    private static GetPublicEventFeedbackQueryHandler Handler(
        EventFixture fixture, FakeCurrentUser user) => new(fixture.Context, user);
}
