using System.Net;
using EventTicket.Application.Features.Ai.Dtos;
using EventTicket.Infrastructure.Ai;
using EventTicket.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EventTicket.Tests.Infrastructure.Ai;

/// <summary>
/// What happens when the provider misbehaves.
///
/// Every test here asserts the same underlying property in a different way: no matter what
/// comes back from the network, the caller receives a value and not an exception. That is
/// the guarantee that keeps a dead provider from breaking event creation and feedback.
/// </summary>
public class GeminiAiServiceTests
{
    private const string SuccessBody = """
        {
          "candidates": [
            {
              "content": { "parts": [ { "text": "A friendly meetup for junior developers." } ], "role": "model" },
              "finishReason": "STOP"
            }
          ]
        }
        """;

    private static readonly EventDescriptionPromptDto SamplePrompt = new()
    {
        Title = "Angular and .NET Meetup",
        Category = "Software",
        TargetAudience = "Junior Developers",
        DurationHours = 4,
        Notes = "Hands-on sessions on Angular 22 and .NET 10"
    };

    [Fact]
    public async Task Returns_the_generated_text_when_the_provider_answers()
    {
        var service = ServiceOver(StubHttpMessageHandler.Returning(HttpStatusCode.OK, SuccessBody));

        var result = await service.GenerateEventDescriptionAsync(SamplePrompt);

        Assert.True(result.IsSuccess);
        Assert.Equal("A friendly meetup for junior developers.", result.Text);
        Assert.Null(result.FailureReason);
    }

    [Fact]
    public async Task Reports_a_timeout_instead_of_throwing_one()
    {
        // What a deadline looks like from inside the client.
        var service = ServiceOver(StubHttpMessageHandler.Throwing(new TaskCanceledException()));

        var result = await service.GenerateEventDescriptionAsync(SamplePrompt);

        Assert.False(result.IsSuccess);
        Assert.Equal(AiFailureReason.Timeout, result.FailureReason);
        Assert.Null(result.Text);
    }

    [Fact]
    public async Task Reports_a_dead_provider_instead_of_throwing()
    {
        var service = ServiceOver(
            StubHttpMessageHandler.Throwing(new HttpRequestException("Connection refused")));

        var result = await service.GenerateEventDescriptionAsync(SamplePrompt);

        Assert.False(result.IsSuccess);
        Assert.Equal(AiFailureReason.ProviderError, result.FailureReason);
    }

    [Fact]
    public async Task Reports_a_quota_refusal_separately_from_a_plain_error()
    {
        var service = ServiceOver(StubHttpMessageHandler.Returning(
            HttpStatusCode.TooManyRequests, """{ "error": { "message": "Quota exceeded" } }"""));

        var result = await service.SummarizeFeedbacksAsync(["Great event."]);

        // Worth distinguishing: the screen can say to try again shortly rather than
        // suggesting something is broken.
        Assert.Equal(AiFailureReason.RateLimited, result.FailureReason);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Reports_any_other_provider_status_as_a_provider_error(HttpStatusCode status)
    {
        var service = ServiceOver(StubHttpMessageHandler.Returning(status, """{ "error": "no" }"""));

        var result = await service.GenerateEventDescriptionAsync(SamplePrompt);

        Assert.False(result.IsSuccess);
        Assert.Equal(AiFailureReason.ProviderError, result.FailureReason);
    }

    [Fact]
    public async Task Reports_an_unreadable_answer_as_a_provider_error()
    {
        var service = ServiceOver(
            StubHttpMessageHandler.Returning(HttpStatusCode.OK, "this is not json at all"));

        var result = await service.GenerateEventDescriptionAsync(SamplePrompt);

        Assert.False(result.IsSuccess);
        Assert.Equal(AiFailureReason.ProviderError, result.FailureReason);
    }

    [Fact]
    public async Task Reports_a_successful_but_empty_answer_as_empty()
    {
        var service = ServiceOver(StubHttpMessageHandler.Returning(
            HttpStatusCode.OK, """{ "candidates": [] }"""));

        var result = await service.GenerateEventDescriptionAsync(SamplePrompt);

        Assert.Equal(AiFailureReason.EmptyResponse, result.FailureReason);
    }

    [Fact]
    public async Task Reports_a_refused_prompt_as_a_provider_error()
    {
        var service = ServiceOver(StubHttpMessageHandler.Returning(
            HttpStatusCode.OK, """{ "promptFeedback": { "blockReason": "SAFETY" } }"""));

        var result = await service.GenerateEventDescriptionAsync(SamplePrompt);

        Assert.False(result.IsSuccess);
        Assert.Equal(AiFailureReason.ProviderError, result.FailureReason);
    }

    [Fact]
    public async Task Does_not_call_the_provider_at_all_when_no_key_is_configured()
    {
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, SuccessBody);
        var service = ServiceOver(handler, apiKey: string.Empty);

        var result = await service.GenerateEventDescriptionAsync(SamplePrompt);

        Assert.Equal(AiFailureReason.Disabled, result.FailureReason);
        // The point is the absence of a request: an unconfigured install must not attempt
        // an unauthenticated call on every button press.
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Does_not_call_the_provider_when_there_is_nothing_to_summarise()
    {
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, SuccessBody);
        var service = ServiceOver(handler);

        var result = await service.SummarizeFeedbacksAsync([]);

        Assert.Equal(AiFailureReason.NothingToProcess, result.FailureReason);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task Sends_the_key_in_a_header_and_the_instruction_it_built_itself()
    {
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, SuccessBody);
        var service = ServiceOver(handler);

        await service.GenerateEventDescriptionAsync(SamplePrompt);

        var request = Assert.IsType<HttpRequestMessage>(handler.LastRequest);

        // In a header, so it stays out of request logs and proxy access logs.
        Assert.True(request.Headers.Contains("x-goog-api-key"));
        Assert.DoesNotContain("key=", request.RequestUri!.Query);

        var body = Assert.IsType<string>(handler.LastRequestBody);

        // The instruction is the one composed in the backend, and the caller-supplied
        // fields arrive as labelled data underneath it.
        Assert.Contains("systemInstruction", body);
        Assert.Contains("You write short marketing descriptions", body);
        Assert.Contains("Angular and .NET Meetup", body);
        Assert.Contains("Junior Developers", body);
    }

    [Fact]
    public async Task Passes_a_caller_cancellation_through_rather_than_calling_it_a_timeout()
    {
        // A browser navigating away is not a provider failure, and reporting it as one would
        // put a misleading warning in the log every time somebody changes their mind.
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var service = ServiceOver(
            StubHttpMessageHandler.Throwing(new TaskCanceledException()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.GenerateEventDescriptionAsync(SamplePrompt, cancelled.Token));
    }

    [Fact]
    public async Task Caps_what_the_model_may_spend_thinking()
    {
        // Left to the provider's default, gemini-3.6-flash took thirty-four seconds to write
        // two sentences and every call died on the attempt deadline. The cap is what makes
        // the feature usable, so it has to actually reach the wire.
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, SuccessBody);

        await ServiceOver(handler, thinkingBudget: 256).GenerateEventDescriptionAsync(SamplePrompt);

        Assert.Contains("\"thinkingConfig\":{\"thinkingBudget\":256}", handler.LastRequestBody);
    }

    [Fact]
    public async Task Leaves_the_thinking_budget_out_when_it_is_not_configured()
    {
        // A model that does not understand the field must never see it: zero is a legal value
        // for some models and this provider answers 400 to it, so "unset" cannot mean "zero".
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, SuccessBody);

        await ServiceOver(handler, thinkingBudget: null).GenerateEventDescriptionAsync(SamplePrompt);

        Assert.DoesNotContain("thinkingConfig", handler.LastRequestBody);
    }

    // -----------------------------------------------------------------------------------

    private static GeminiAiService ServiceOver(
        StubHttpMessageHandler handler,
        string apiKey = "test-key",
        int? thinkingBudget = 256)
    {
        var options = new AiOptions
        {
            Enabled = true,
            ApiKey = apiKey,
            BaseUrl = "https://generativelanguage.googleapis.test/",
            Model = "gemini-3.6-flash",
            ThinkingBudget = thinkingBudget
        };

        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri(options.BaseUrl)
        };

        if (!string.IsNullOrEmpty(apiKey))
        {
            httpClient.DefaultRequestHeaders.Add("x-goog-api-key", apiKey);
        }

        return new GeminiAiService(
            httpClient,
            Options.Create(options),
            NullLogger<GeminiAiService>.Instance);
    }
}
