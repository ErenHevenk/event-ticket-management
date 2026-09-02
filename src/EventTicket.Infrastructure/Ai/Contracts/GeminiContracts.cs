namespace EventTicket.Infrastructure.Ai.Contracts;

/// <summary>
/// The wire shape of the Gemini generateContent endpoint. These types exist only inside
/// Infrastructure - nothing above this layer knows the provider has a "candidates" array.
/// Serialization uses a camelCase policy, so the property names here are the .NET spelling
/// of the JSON field names.
/// </summary>
internal sealed record GeminiRequest(
    GeminiContent SystemInstruction,
    IReadOnlyList<GeminiContent> Contents,
    GeminiGenerationConfig GenerationConfig);

internal sealed record GeminiContent(IReadOnlyList<GeminiPart> Parts, string? Role = null);

internal sealed record GeminiPart(string Text);

internal sealed record GeminiGenerationConfig(
    double Temperature,
    int MaxOutputTokens,
    GeminiThinkingConfig? ThinkingConfig = null);

/// <summary>
/// Caps what the model may spend thinking. Omitted from the request when null - the
/// serializer drops nulls - so a provider that does not understand the field never sees it.
/// </summary>
internal sealed record GeminiThinkingConfig(int ThinkingBudget);

internal sealed record GeminiResponse(
    IReadOnlyList<GeminiCandidate>? Candidates,
    GeminiPromptFeedback? PromptFeedback);

internal sealed record GeminiCandidate(GeminiContent? Content, string? FinishReason);

/// <summary>Set when the provider refused the prompt outright rather than answering it.</summary>
internal sealed record GeminiPromptFeedback(string? BlockReason);
