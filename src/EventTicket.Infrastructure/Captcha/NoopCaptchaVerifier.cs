using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Infrastructure.Captcha;

/// <summary>
/// What gets registered when no provider secret is configured - the same shape
/// <c>DisabledAiService</c> already has for the assist feature. Having a real
/// implementation of the "off" state, rather than leaving <see cref="ICaptchaVerifier"/>
/// unregistered, is what lets the whole application build, run and be demonstrated on a
/// machine with no CAPTCHA provider set up: purchasing behaves exactly as it does today.
/// </summary>
public sealed class NoopCaptchaVerifier : ICaptchaVerifier
{
    public Task<bool> VerifyAsync(string? token, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}
