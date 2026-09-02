using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Ai.Dtos;
using EventTicket.Infrastructure.Ai.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace EventTicket.Infrastructure.Ai;

/// <summary>
/// Talks to the Gemini generateContent endpoint.
///
/// The method bodies are mostly failure handling, and that is the point: an assist that
/// cannot be produced comes back as an <see cref="AiResult"/> failure, never as an
/// exception escaping into the request pipeline. Creating an event and reading feedback
/// keep working with the provider unreachable, out of quota, or simply switched off.
/// </summary>
public sealed class GeminiAiService(
    HttpClient httpClient,
    IOptions<AiOptions> options,
    ILogger<GeminiAiService> logger) : IAiService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private readonly AiOptions _options = options.Value;

    public Task<AiResult> GenerateEventDescriptionAsync(
        EventDescriptionPromptDto prompt,
        CancellationToken cancellationToken = default) =>
        CompleteAsync(
            AiPromptFactory.DescriptionSystemInstruction,
            AiPromptFactory.BuildDescriptionPrompt(prompt),
            nameof(GenerateEventDescriptionAsync),
            cancellationToken);

    public Task<AiResult> SummarizeFeedbacksAsync(
        IReadOnlyCollection<string> comments,
        CancellationToken cancellationToken = default)
    {
        if (comments.Count == 0)
        {
            return Task.FromResult(AiResult.Failure(AiFailureReason.NothingToProcess));
        }

        return CompleteAsync(
            AiPromptFactory.SummarySystemInstruction,
            AiPromptFactory.BuildSummaryPrompt(comments),
            nameof(SummarizeFeedbacksAsync),
            cancellationToken);
    }

    private async Task<AiResult> CompleteAsync(
        string systemInstruction,
        string userPrompt,
        string operation,
        CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
        {
            logger.LogInformation("{Operation} skipped: no provider is configured.", operation);
            return AiResult.Failure(AiFailureReason.Disabled);
        }

        var request = new GeminiRequest(
            SystemInstruction: new GeminiContent([new GeminiPart(systemInstruction)]),
            Contents: [new GeminiContent([new GeminiPart(userPrompt)], Role: "user")],
            GenerationConfig: new GeminiGenerationConfig(
                _options.Temperature,
                _options.MaxOutputTokens,
                _options.ThinkingBudget is { } budget ? new GeminiThinkingConfig(budget) : null));

        // The key travels in a header rather than the query string so it stays out of
        // request logs and proxy access logs.
        var path = $"v1beta/models/{_options.Model}:generateContent";

        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                path, request, SerializerOptions, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return await LogAndMapFailureAsync(response, operation, cancellationToken);
            }

            var payload = await response.Content.ReadFromJsonAsync<GeminiResponse>(
                SerializerOptions, cancellationToken);

            return ReadText(payload, operation);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The caller went away - the browser navigated, the request was aborted. This is
            // not a provider failure, so let it propagate and end the request quietly.
            throw;
        }
        catch (TimeoutRejectedException)
        {
            logger.LogWarning(
                "{Operation} timed out after {Seconds}s.", operation, _options.TotalTimeoutSeconds);
            return AiResult.Failure(AiFailureReason.Timeout);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("{Operation} was cut off by its deadline.", operation);
            return AiResult.Failure(AiFailureReason.Timeout);
        }
        catch (BrokenCircuitException)
        {
            // Enough recent calls failed that the breaker opened. Failing instantly is the
            // correct behaviour here: it protects the request threads while the provider
            // recovers, and the organizer still gets an answer immediately.
            logger.LogWarning("{Operation} short-circuited: the provider circuit is open.", operation);
            return AiResult.Failure(AiFailureReason.ProviderError);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "{Operation} could not reach the provider.", operation);
            return AiResult.Failure(AiFailureReason.ProviderError);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "{Operation} received a response it could not read.", operation);
            return AiResult.Failure(AiFailureReason.ProviderError);
        }
    }

    private async Task<AiResult> LogAndMapFailureAsync(
        HttpResponseMessage response,
        string operation,
        CancellationToken cancellationToken)
    {
        // The provider puts the useful part of an error in the body, so read it before
        // deciding anything. It is logged and never returned to the browser.
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        logger.LogWarning(
            "{Operation} failed with {StatusCode}. Provider said: {Body}",
            operation,
            (int)response.StatusCode,
            Truncate(body));

        return response.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => AiResult.Failure(AiFailureReason.RateLimited),
            _ => AiResult.Failure(AiFailureReason.ProviderError)
        };
    }

    private AiResult ReadText(GeminiResponse? payload, string operation)
    {
        if (payload?.PromptFeedback?.BlockReason is { Length: > 0 } blockReason)
        {
            logger.LogWarning("{Operation} was refused by the provider: {Reason}.", operation, blockReason);
            return AiResult.Failure(AiFailureReason.ProviderError);
        }

        var text = payload?.Candidates?
            .FirstOrDefault()?.Content?.Parts?
            .Select(part => part.Text)
            .FirstOrDefault(part => !string.IsNullOrWhiteSpace(part));

        if (string.IsNullOrWhiteSpace(text))
        {
            logger.LogWarning("{Operation} came back empty.", operation);
            return AiResult.Failure(AiFailureReason.EmptyResponse);
        }

        return AiResult.Success(text.Trim());
    }

    private static string Truncate(string value) =>
        value.Length <= 500 ? value : value[..500];
}
