using EventTicket.Application.Features.Ai.Dtos;

namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// The boundary between this application and whichever language model provider is
/// configured. Application depends on this interface only; the HTTP client, the API key,
/// the request shape and the prompt text all live in Infrastructure.
///
/// Two rules hold for every implementation:
/// it builds its own prompt from the structured arguments given here, and it never throws
/// for a provider problem - a failure comes back as an <see cref="AiResult"/> so the
/// caller can carry on without the assist.
/// </summary>
public interface IAiService
{
    /// <summary>
    /// Proposes a description an organizer can edit before saving. Nothing written here is
    /// ever persisted or published on its own.
    /// </summary>
    Task<AiResult> GenerateEventDescriptionAsync(
        EventDescriptionPromptDto prompt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Condenses participant comments into a short read for the organizer. The original
    /// comments stay exactly as they were written; this is an extra view, not a replacement.
    /// </summary>
    Task<AiResult> SummarizeFeedbacksAsync(
        IReadOnlyCollection<string> comments,
        CancellationToken cancellationToken = default);
}
