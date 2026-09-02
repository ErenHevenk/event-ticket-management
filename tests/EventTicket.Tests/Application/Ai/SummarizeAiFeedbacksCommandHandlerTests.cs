using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Ai.Commands.SummarizeAiFeedbacks;
using EventTicket.Application.Features.Ai.Dtos;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Ai;

/// <summary>
/// The handler between the organizer and the provider. Its job is to decide who may ask,
/// what gets sent, and when not to ask at all - the provider itself is stubbed here, since
/// what it answers is tested against the real client elsewhere.
/// </summary>
public class SummarizeAiFeedbacksCommandHandlerTests
{
    [Fact]
    public async Task Sends_the_comments_and_returns_what_came_back()
    {
        using var fixture = EventFixture.Completed();
        AddComment(fixture, 5, "The hands-on part was the best bit.");
        AddComment(fixture, 4, "The last session ran over.");

        var sent = default(IReadOnlyCollection<string>);
        var aiService = ServiceReturning(AiResult.Success("Mostly positive."), captured => sent = captured);

        var response = await Handle(fixture, fixture.AsOrganizer(), aiService);

        Assert.True(response.Success);
        Assert.Equal("Mostly positive.", response.Text);
        Assert.Null(response.FailureReason);

        Assert.NotNull(sent);
        Assert.Equal(2, sent!.Count);
        Assert.Contains("The hands-on part was the best bit.", sent);
    }

    [Fact]
    public async Task Does_not_ask_the_provider_when_there_are_no_comments()
    {
        using var fixture = EventFixture.Completed();

        var aiService = ServiceReturning(AiResult.Success("should never be used"));

        var response = await Handle(fixture, fixture.AsOrganizer(), aiService);

        Assert.False(response.Success);
        Assert.Equal(nameof(AiFailureReason.NothingToProcess), response.FailureReason);

        // The absence of the call is the point: an empty event must not spend a request, or
        // any money, on summarising nothing.
        await aiService.DidNotReceive().SummarizeFeedbacksAsync(
            Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Leaves_out_ratings_that_came_without_a_comment()
    {
        using var fixture = EventFixture.Completed();
        AddComment(fixture, 5, "Worth summarising.");
        AddComment(fixture, 4, null);
        AddComment(fixture, 3, "   ");
        AddComment(fixture, 2, "\t\n\t");

        // The three below are the ones that matter. Npgsql renders Trim() as
        // btrim(comment, E' \t\n\r'), so a SQL-side guard removes the two above and leaves
        // these: a non-breaking space, a form feed and a vertical tab are whitespace to
        // .NET and ordinary characters to that btrim call. Deciding it in .NET is what makes
        // the answer the same in memory and against PostgreSQL.
        AddComment(fixture, 1, new string((char)0x00A0, 2));   // non-breaking spaces
        AddComment(fixture, 1, ((char)0x000C).ToString());     // a form feed
        AddComment(fixture, 1, ((char)0x000B).ToString());     // a vertical tab

        var sent = default(IReadOnlyCollection<string>);
        var aiService = ServiceReturning(AiResult.Success("summary"), captured => sent = captured);

        await Handle(fixture, fixture.AsOrganizer(), aiService);

        // Neither a missing comment nor one that is only whitespace is worth a slot in the
        // request. The submit handler will not create the second kind, but a row written by
        // a migration or by hand can be, and it still must not travel to the provider.
        Assert.NotNull(sent);
        Assert.Equal(["Worth summarising."], sent);
    }

    [Fact]
    public async Task Sends_at_most_the_documented_number_of_comments()
    {
        using var fixture = EventFixture.Completed();

        for (var index = 0; index < SummarizeAiFeedbacksCommandHandler.MaxCommentsSent + 15; index++)
        {
            AddComment(fixture, 5, $"Comment {index}", EventFixture.Now.AddMinutes(-index));
        }

        var sent = default(IReadOnlyCollection<string>);
        var aiService = ServiceReturning(AiResult.Success("summary"), captured => sent = captured);

        await Handle(fixture, fixture.AsOrganizer(), aiService);

        Assert.NotNull(sent);
        Assert.Equal(SummarizeAiFeedbacksCommandHandler.MaxCommentsSent, sent!.Count);

        // The newest are the ones an organizer wants summarised, so the cap takes from the
        // top rather than from wherever the database happened to return rows.
        Assert.Contains("Comment 0", sent);
        Assert.DoesNotContain($"Comment {SummarizeAiFeedbacksCommandHandler.MaxCommentsSent + 14}", sent);
    }

    [Fact]
    public async Task Refuses_an_organizer_who_does_not_run_this_event()
    {
        using var fixture = EventFixture.Completed();
        AddComment(fixture, 1, "Not for the wrong organizer to read, summarised or otherwise.");

        var aiService = ServiceReturning(AiResult.Success("should never be used"));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Handle(fixture, fixture.AsOtherOrganizer(), aiService));

        // Refusing after sending the comments would leak them to the provider anyway.
        await aiService.DidNotReceive().SummarizeFeedbacksAsync(
            Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Lets_an_admin_summarise_an_event_they_do_not_organize()
    {
        using var fixture = EventFixture.Completed();
        AddComment(fixture, 5, "Visible to an admin.");

        var response = await Handle(
            fixture, fixture.AsAdmin(), ServiceReturning(AiResult.Success("Positive.")));

        Assert.True(response.Success);
    }

    [Theory]
    [InlineData(AiFailureReason.Timeout)]
    [InlineData(AiFailureReason.ProviderError)]
    [InlineData(AiFailureReason.RateLimited)]
    [InlineData(AiFailureReason.Disabled)]
    public async Task Passes_a_provider_failure_through_without_throwing(AiFailureReason reason)
    {
        using var fixture = EventFixture.Completed();
        AddComment(fixture, 5, "Something to summarise.");

        var response = await Handle(
            fixture, fixture.AsOrganizer(), ServiceReturning(AiResult.Failure(reason)));

        Assert.False(response.Success);
        Assert.Null(response.Text);
        Assert.Equal(reason.ToString(), response.FailureReason);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        using var fixture = EventFixture.Completed();

        var handler = new SummarizeAiFeedbacksCommandHandler(
            fixture.Context, fixture.AsOrganizer(), ServiceReturning(AiResult.Success("x")));

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new SummarizeAiFeedbacksCommand(Guid.CreateVersion7()), CancellationToken.None));
    }

    // -----------------------------------------------------------------------------------

    private static void AddComment(
        EventFixture fixture,
        int rating,
        string? comment,
        DateTimeOffset? createdDate = null)
    {
        var participant = fixture.AddParticipant($"Participant {Guid.NewGuid():N}");
        fixture.AddFeedback(participant, rating, comment, createdDate);
    }

    private static IAiService ServiceReturning(
        AiResult result,
        Action<IReadOnlyCollection<string>>? capture = null)
    {
        var service = Substitute.For<IAiService>();

        service
            .SummarizeFeedbacksAsync(
                Arg.Do<IReadOnlyCollection<string>>(comments => capture?.Invoke(comments)),
                Arg.Any<CancellationToken>())
            .Returns(result);

        return service;
    }

    private static Task<AiAssistResponseDto> Handle(
        EventFixture fixture,
        FakeCurrentUser user,
        IAiService aiService)
    {
        var handler = new SummarizeAiFeedbacksCommandHandler(fixture.Context, user, aiService);

        return handler.Handle(
            new SummarizeAiFeedbacksCommand(fixture.EventId), CancellationToken.None);
    }
}
