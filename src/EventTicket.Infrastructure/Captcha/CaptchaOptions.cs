namespace EventTicket.Infrastructure.Captcha;

/// <summary>
/// Everything a real CAPTCHA provider would need to reach it - the same split
/// <see cref="Ai.AiOptions"/> already holds to: the secret is never one of these values in
/// source control, it comes from user-secrets in development and from the environment
/// everywhere else. appsettings.json carries only <see cref="Enabled"/>, which is harmless.
/// </summary>
public sealed class CaptchaOptions
{
    public const string SectionName = "Captcha";

    /// <summary>
    /// Turns verification off deliberately. With no secret configured it is off anyway
    /// (see <see cref="IsConfigured"/>), so this exists for the case where a secret is
    /// present but the team wants verification disabled without removing it.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Injected from user-secrets or the environment. Empty means no provider is set up.</summary>
    public string SecretKey { get; set; } = string.Empty;

    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(SecretKey);
}
