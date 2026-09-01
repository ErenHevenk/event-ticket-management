using System.ComponentModel.DataAnnotations;

namespace EventTicket.Infrastructure.Ai;

/// <summary>
/// Everything the assist feature needs to reach its provider.
///
/// The key is never one of these values in source control: it comes from user-secrets in
/// development and from the environment everywhere else. appsettings.json carries only the
/// harmless parts - the endpoint, the model name and the deadlines.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>
    /// Turns the feature off deliberately. With no key configured it is off anyway, so this
    /// exists for the case where a key is present but the team wants the assists disabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    [Required]
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/";

    /// <summary>
    /// The model id, kept in configuration because provider model names move faster than
    /// this codebase does. A wrong name shows up as a 404 from the provider, which the
    /// service reports as a failed assist rather than an application error.
    /// </summary>
    [Required]
    public string Model { get; set; } = "gemini-2.5-flash";

    /// <summary>Injected from user-secrets or the environment. Empty means the feature is off.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Deadline for a single attempt.</summary>
    [Range(1, 60)]
    public int AttemptTimeoutSeconds { get; set; } = 5;

    /// <summary>
    /// Hard ceiling for the whole call including retries. Nothing the organizer triggers
    /// can occupy a request thread for longer than this.
    /// </summary>
    [Range(1, 120)]
    public int TotalTimeoutSeconds { get; set; } = 12;

    /// <summary>One retry covers a dropped connection without doubling a slow provider.</summary>
    [Range(0, 5)]
    public int MaxRetryAttempts { get; set; } = 1;

    /// <summary>Caps the length of a generated description or summary.</summary>
    [Range(64, 4096)]
    public int MaxOutputTokens { get; set; } = 600;

    /// <summary>Some variation is welcome in a description draft, but not much.</summary>
    [Range(0, 2)]
    public double Temperature { get; set; } = 0.7;

    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(ApiKey);
}
