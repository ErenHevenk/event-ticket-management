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
    public string Model { get; set; } = "gemini-3.6-flash";

    /// <summary>Injected from user-secrets or the environment. Empty means the feature is off.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Deadline for a single attempt. Measured against the real provider with the real
    /// system instruction: a description draft takes thirteen to fourteen seconds, so thirty
    /// is roughly twice the observed cost and still gives up on a dead connection promptly.
    /// </summary>
    [Range(1, 60)]
    public int AttemptTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Hard ceiling for the whole call including retries. Nothing the organizer triggers
    /// can occupy a request thread for longer than this.
    ///
    /// It is deliberately less than two full attempts. A connection that drops fast still
    /// gets a genuine second try, but an attempt that burns its whole deadline does not get
    /// to double the wait - the organizer is told it failed and both screens offer them a
    /// Try again they control themselves.
    /// </summary>
    [Range(1, 120)]
    public int TotalTimeoutSeconds { get; set; } = 45;

    /// <summary>One retry covers a dropped connection without doubling a slow provider.</summary>
    [Range(0, 5)]
    public int MaxRetryAttempts { get; set; } = 1;

    /// <summary>
    /// Caps a generated description or summary - and, on a thinking model, **the thinking as
    /// well as the answer**. That shared budget is a trap worth spelling out: at 600 the model
    /// spent 575 tokens thinking, left 21 for prose, and returned a sentence chopped off in
    /// the middle of a word with `finishReason: MAX_TOKENS`. Nothing failed, so the organizer
    /// simply got a broken draft.
    ///
    /// 1500 leaves room for both: the same request then finishes with `STOP` on about 200
    /// tokens of prose. Raise it, never lower it, without measuring `thoughtsTokenCount`.
    /// </summary>
    [Range(64, 4096)]
    public int MaxOutputTokens { get; set; } = 1500;

    /// <summary>Some variation is welcome in a description draft, but not much.</summary>
    [Range(0, 2)]
    public double Temperature { get; set; } = 0.7;

    /// <summary>
    /// Steers how much the model spends thinking before it answers.
    ///
    /// It is a **hint, not a ceiling** - asked for 256, this model still reported 448 to 575
    /// thinking tokens. It matters anyway, because the latency difference is the difference
    /// between a usable assist and one nobody waits for: left to the provider's own default a
    /// draft took **thirty-four seconds**, and with this set it takes thirteen to fourteen.
    /// The prose is no worse for it - neither task here is reasoning work, both are "write
    /// this up in the house style".
    ///
    /// Whatever it is set to, <see cref="MaxOutputTokens"/> has to cover the thinking as well
    /// as the answer. See the note there.
    ///
    /// Null omits the field entirely and lets the provider decide, which is the right setting
    /// for a model that does not accept it. Zero is a legal value for some models and is
    /// **rejected with a 400 by this one**, so do not reach for it as a way to switch thinking
    /// off.
    /// </summary>
    [Range(0, 24576)]
    public int? ThinkingBudget { get; set; } = 256;

    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(ApiKey);
}
