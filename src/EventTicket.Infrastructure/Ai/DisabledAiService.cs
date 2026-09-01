using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Ai.Dtos;

namespace EventTicket.Infrastructure.Ai;

/// <summary>
/// What gets registered when no provider key is configured.
///
/// Having a real implementation of the "off" state, rather than leaving IAiService
/// unregistered, is what lets the whole application build, run, and be demonstrated on a
/// machine with no API key: the assist buttons report that the feature is unavailable and
/// every other screen behaves exactly as it does in production.
/// </summary>
public sealed class DisabledAiService : IAiService
{
    private static readonly Task<AiResult> Disabled =
        Task.FromResult(AiResult.Failure(AiFailureReason.Disabled));

    public Task<AiResult> GenerateEventDescriptionAsync(
        EventDescriptionPromptDto prompt,
        CancellationToken cancellationToken = default) => Disabled;

    public Task<AiResult> SummarizeFeedbacksAsync(
        IReadOnlyCollection<string> comments,
        CancellationToken cancellationToken = default) => Disabled;
}
