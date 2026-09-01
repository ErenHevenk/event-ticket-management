using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Feedback.Dtos;
using EventTicket.Application.Features.Feedback.Queries.GetEventFeedbackSummaryStats;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Feedback;

public class GetEventFeedbackSummaryStatsQueryHandlerTests
{
    [Fact]
    public async Task Counts_the_responses_and_averages_the_stars()
    {
        using var fixture = EventFixture.Completed();
        AddRatings(fixture, 5, 4, 4);

        var stats = await Handle(fixture, fixture.AsOrganizer());

        Assert.Equal(3, stats.TotalCount);
        Assert.Equal(4.33, stats.AverageRating);
    }

    [Fact]
    public async Task Rounds_a_midpoint_away_from_zero_rather_than_to_even()
    {
        // 33 stars over 8 responses is exactly 4.125. Away from zero gives 4.13; the .NET
        // default of banker's rounding would give 4.12. Pinning it means the number on the
        // screen does not quietly change if the rounding mode is ever edited.
        using var fixture = EventFixture.Completed();
        AddRatings(fixture, 5, 5, 5, 5, 4, 4, 4, 1);

        var stats = await Handle(fixture, fixture.AsOrganizer());

        Assert.Equal(4.13, stats.AverageRating);
    }

    [Fact]
    public async Task Reports_every_star_from_one_to_five_even_when_nobody_chose_it()
    {
        using var fixture = EventFixture.Completed();
        AddRatings(fixture, 5, 5, 3);

        var stats = await Handle(fixture, fixture.AsOrganizer());

        // A chart that only receives the ratings that happen to exist collapses into a
        // different shape every time. The gaps have to come back as zeroes.
        Assert.Equal([1, 2, 3, 4, 5], stats.RatingDistribution.Keys.Order());
        Assert.Equal(0, stats.RatingDistribution[1]);
        Assert.Equal(0, stats.RatingDistribution[2]);
        Assert.Equal(1, stats.RatingDistribution[3]);
        Assert.Equal(0, stats.RatingDistribution[4]);
        Assert.Equal(2, stats.RatingDistribution[5]);
    }

    [Fact]
    public async Task Answers_with_zeroes_for_an_event_nobody_has_reviewed()
    {
        using var fixture = EventFixture.Completed();

        var stats = await Handle(fixture, fixture.AsOrganizer());

        // Not null, and not a division by zero: an organizer opening a fresh event still
        // gets a shape the screen can render.
        Assert.Equal(0, stats.TotalCount);
        Assert.Equal(0d, stats.AverageRating);
        Assert.Equal(5, stats.RatingDistribution.Count);
        Assert.All(stats.RatingDistribution.Values, count => Assert.Equal(0, count));
    }

    [Fact]
    public async Task A_rating_left_without_a_comment_still_counts()
    {
        using var fixture = EventFixture.Completed();
        var pat = fixture.AddParticipant("Pat Participant");
        fixture.AddFeedback(pat, 4, comment: null);

        var stats = await Handle(fixture, fixture.AsOrganizer());

        Assert.Equal(1, stats.TotalCount);
        Assert.Equal(4d, stats.AverageRating);
    }

    [Fact]
    public async Task Refuses_an_organizer_who_does_not_run_this_event()
    {
        using var fixture = EventFixture.Completed();
        AddRatings(fixture, 5);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Handle(fixture, fixture.AsOtherOrganizer()));
    }

    [Fact]
    public async Task Lets_an_admin_read_an_event_they_do_not_organize()
    {
        using var fixture = EventFixture.Completed();
        AddRatings(fixture, 3);

        var stats = await Handle(fixture, fixture.AsAdmin());

        Assert.Equal(1, stats.TotalCount);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        using var fixture = EventFixture.Completed();

        var handler = new GetEventFeedbackSummaryStatsQueryHandler(
            fixture.Context, fixture.AsOrganizer());

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetEventFeedbackSummaryStatsQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    // -----------------------------------------------------------------------------------

    private static void AddRatings(EventFixture fixture, params int[] ratings)
    {
        var index = 0;

        foreach (var rating in ratings)
        {
            var participant = fixture.AddParticipant($"Participant {index++}");
            fixture.AddFeedback(participant, rating, comment: null);
        }
    }

    private static Task<FeedbackSummaryStatsDto> Handle(
        EventFixture fixture,
        FakeCurrentUser user)
    {
        var handler = new GetEventFeedbackSummaryStatsQueryHandler(fixture.Context, user);

        return handler.Handle(
            new GetEventFeedbackSummaryStatsQuery(fixture.EventId), CancellationToken.None);
    }
}
