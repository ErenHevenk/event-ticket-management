namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// The boundary between this application and whichever CAPTCHA provider is ever configured -
/// the same shape as <see cref="IAiService"/>: Application depends on this interface only,
/// nothing about a provider's API, secret or widget lives here.
///
/// No provider is configured today (ADR-0311), so the only implementation registered is a
/// verifier that always answers <c>true</c>. This exists as a seam a real provider can be
/// wired into later under suspicious traffic, not as a live check.
/// </summary>
public interface ICaptchaVerifier
{
    /// <summary>
    /// Whether <paramref name="token"/> is a real, unused solution to a challenge. Never
    /// throws for a provider problem - a verifier that cannot reach its provider answers
    /// <c>false</c>, the same as a genuinely failed challenge, so the caller has one refusal
    /// to handle rather than two.
    /// </summary>
    Task<bool> VerifyAsync(string? token, CancellationToken cancellationToken = default);
}
