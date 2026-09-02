using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Feedback.Queries.GetEventFeedbacks;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Feedback;

public class GetEventFeedbacksQueryHandlerTests
{
    [Fact]
    public async Task Returns_the_newest_comment_first_with_the_name_of_its_author()
    {
        using var fixture = EventFixture.Completed();
        var pat = fixture.AddParticipant("Pat Participant");
        var robin = fixture.AddParticipant("Robin Participant");

        fixture.AddFeedback(pat, 5, "Wrote this first.", EventFixture.Now.AddHours(-2));
        fixture.AddFeedback(robin, 4, "Wrote this second.", EventFixture.Now);

        var result = await Handler(fixture, fixture.AsOrganizer())
            .Handle(new GetEventFeedbacksQuery(fixture.EventId), CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
        Assert.Collection(
            result.Items,
            first =>
            {
                Assert.Equal("Wrote this second.", first.Comment);
                Assert.Equal("Robin Participant", first.UserName);
            },
            second =>
            {
                Assert.Equal("Wrote this first.", second.Comment);
                Assert.Equal("Pat Participant", second.UserName);
            });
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

        var handler = Handler(fixture, fixture.AsOrganizer());

        var firstPage = await handler.Handle(
            new GetEventFeedbacksQuery(fixture.EventId, Page: 1, PageSize: 2), CancellationToken.None);

        Assert.Equal(5, firstPage.TotalCount);
        Assert.Equal(3, firstPage.TotalPages);
        Assert.False(firstPage.HasPrevious);
        Assert.True(firstPage.HasNext);
        Assert.Equal(["Comment 0", "Comment 1"], firstPage.Items.Select(item => item.Comment));

        var lastPage = await handler.Handle(
            new GetEventFeedbacksQuery(fixture.EventId, Page: 3, PageSize: 2), CancellationToken.None);

        Assert.True(lastPage.HasPrevious);
        Assert.False(lastPage.HasNext);
        // The tail of the list, and no overlap with the first page.
        Assert.Equal(["Comment 4"], lastPage.Items.Select(item => item.Comment));
    }

    [Fact]
    public async Task Returns_an_empty_page_rather_than_failing_when_there_is_no_feedback()
    {
        using var fixture = EventFixture.Completed();

        var result = await Handler(fixture, fixture.AsOrganizer())
            .Handle(new GetEventFeedbacksQuery(fixture.EventId), CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
        Assert.False(result.HasNext);
    }

    [Fact]
    public async Task Refuses_an_organizer_who_does_not_run_this_event()
    {
        using var fixture = EventFixture.Completed();
        var pat = fixture.AddParticipant("Pat Participant");
        fixture.AddFeedback(pat, 2, "Something the wrong organizer must not read.");

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Handler(fixture, fixture.AsOtherOrganizer())
                .Handle(new GetEventFeedbacksQuery(fixture.EventId), CancellationToken.None));
    }

    [Fact]
    public async Task Lets_an_admin_read_an_event_they_do_not_organize()
    {
        using var fixture = EventFixture.Completed();
        var pat = fixture.AddParticipant("Pat Participant");
        fixture.AddFeedback(pat, 5, "Visible to an admin.");

        var result = await Handler(fixture, fixture.AsAdmin())
            .Handle(new GetEventFeedbacksQuery(fixture.EventId), CancellationToken.None);

        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        using var fixture = EventFixture.Completed();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Handler(fixture, fixture.AsOrganizer())
                .Handle(new GetEventFeedbacksQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    private static GetEventFeedbacksQueryHandler Handler(EventFixture fixture, FakeCurrentUser user) =>
        new(fixture.Context, user);
}
