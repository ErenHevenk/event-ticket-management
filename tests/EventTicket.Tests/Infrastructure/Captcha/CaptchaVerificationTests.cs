using EventTicket.Application.Common.Interfaces;
using EventTicket.Infrastructure;
using EventTicket.Infrastructure.Captcha;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventTicket.Tests.Infrastructure.Captcha;

/// <summary>
/// ADR-0510: a seam for a real provider, not a live check today. What has to hold is that
/// the application resolves and runs the same way with no provider configured - which is
/// every environment today - as it would with one, and that the "on" logic (unreachable in
/// production right now) is at least correct on its own terms.
/// </summary>
public class CaptchaVerificationTests
{
    [Fact]
    public void Not_configured_with_no_secret_even_though_enabled()
    {
        var options = new CaptchaOptions { Enabled = true, SecretKey = "" };

        Assert.False(options.IsConfigured);
    }

    [Fact]
    public void Not_configured_when_disabled_even_with_a_secret()
    {
        // The escape hatch AiOptions already has: a secret present but the team wants
        // verification off without removing it.
        var options = new CaptchaOptions { Enabled = false, SecretKey = "a-real-looking-secret" };

        Assert.False(options.IsConfigured);
    }

    [Fact]
    public void Configured_only_when_both_hold()
    {
        var options = new CaptchaOptions { Enabled = true, SecretKey = "a-real-looking-secret" };

        Assert.True(options.IsConfigured);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("obviously-not-a-real-solved-challenge")]
    public async Task The_noop_verifier_answers_true_for_anything(string? token)
    {
        var result = await new NoopCaptchaVerifier().VerifyAsync(token, CancellationToken.None);

        Assert.True(result);
    }

    [Fact]
    public void The_application_resolves_the_noop_verifier_with_no_secret_configured()
    {
        // No Captcha:SecretKey in the settings below - which is every real environment
        // today, since nothing puts one in appsettings.json or user-secrets yet.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:" + DependencyInjection.ConnectionStringName] =
                    "Host=localhost;Port=5433;Database=eventticket;Username=eventticket;Password=unused",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        using var provider = services.BuildServiceProvider();
        var verifier = provider.GetRequiredService<ICaptchaVerifier>();

        Assert.IsType<NoopCaptchaVerifier>(verifier);
    }
}
