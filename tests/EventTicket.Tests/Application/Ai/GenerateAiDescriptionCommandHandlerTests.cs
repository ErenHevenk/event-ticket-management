using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Ai.Commands.GenerateAiDescription;
using EventTicket.Application.Features.Ai.Dtos;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Ai;

/// <summary>
/// The description handler does two things: it hands the form's fields to the provider, and
/// it decides which outcomes belong in the audit trail. What the provider answers is tested
/// against the real client in <c>GeminiAiServiceTests</c>; what the trail should hold is the
/// decision recorded in <c>AiAuditActions</c>, and this is where it is held down.
/// </summary>
public class GenerateAiDescriptionCommandHandlerTests
{
    private static readonly GenerateAiDescriptionCommand Command =
        new("Angular and .NET Meetup", "Software", "Junior Developers", 4, "Hands-on sessions");

    [Fact]
    public async Task Returns_the_draft_and_saves_nothing()
    {
        var auditTrail = new AuditTrail();

        var response = await Handle(AiResult.Success("A friendly meetup."), auditTrail);

        Assert.True(response.Success);
        Assert.Equal("A friendly meetup.", response.Text);

        // Nothing was written and nothing failed. The organizer edits the draft and saves the
        // event themselves (ADR-0009), so there is nothing here for a trail to describe.
        Assert.Empty(auditTrail.Entries);
    }

    [Theory]
    [InlineData(AiFailureReason.Timeout, "AssistTimedOut")]
    [InlineData(AiFailureReason.ProviderError, "AssistProviderFailed")]
    [InlineData(AiFailureReason.RateLimited, "AssistRateLimited")]
    [InlineData(AiFailureReason.EmptyResponse, "AssistReturnedNothing")]
    public async Task Records_a_provider_that_was_reached_and_misbehaved(
        AiFailureReason reason, string expectedAction)
    {
        var auditTrail = new AuditTrail();

        await Handle(AiResult.Failure(reason), auditTrail);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal(expectedAction, recorded.Action);
        Assert.Equal("Assist", recorded.EntityName);

        // A description draft belongs to no event yet - there is nothing to point at.
        Assert.Null(recorded.EntityId);
    }

    [Fact]
    public async Task Records_nothing_when_no_provider_is_configured()
    {
        // Disabled is this installation's own configuration, not an external service failing.
        // Recording it would write a row on every button press of an unconfigured install.
        var auditTrail = new AuditTrail();

        var response = await Handle(AiResult.Failure(AiFailureReason.Disabled), auditTrail);

        Assert.Equal(nameof(AiFailureReason.Disabled), response.FailureReason);
        Assert.Empty(auditTrail.Entries);
    }

    // -----------------------------------------------------------------------------------

    private static Task<AiAssistResponseDto> Handle(AiResult result, AuditTrail auditTrail)
    {
        var aiService = Substitute.For<IAiService>();
        aiService
            .GenerateEventDescriptionAsync(Arg.Any<EventDescriptionPromptDto>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(result));

        return new GenerateAiDescriptionCommandHandler(aiService, auditTrail)
            .Handle(Command, CancellationToken.None);
    }
}
