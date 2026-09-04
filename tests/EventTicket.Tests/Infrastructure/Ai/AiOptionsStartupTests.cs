using EventTicket.Infrastructure;
using EventTicket.Infrastructure.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace EventTicket.Tests.Infrastructure.Ai;

/// <summary>
/// ADR-0010 promises that a misconfigured assist costs the assists and nothing else: the
/// API still starts, still serves every other endpoint, and reports the assists unavailable.
///
/// The gap this suite closes is narrower than that and easy to miss. <see cref="AiOptions"/>
/// validates itself with DataAnnotations, but the resilience handler underneath validates
/// separately at the same moment - so a value this class calls legal can still be refused
/// one layer down, and the failure is not a disabled assist, it is a process that exits
/// before Kestrel binds a port. Every value <see cref="AiOptions"/> accepts has to start.
///
/// <see cref="IStartupValidator"/> is what runs both sets of rules during host startup, so
/// calling it here reproduces exactly the boot that failed rather than an approximation.
/// </summary>
public class AiOptionsStartupTests
{
    private static void ValidateStartupWith(params (string Key, string Value)[] aiSettings)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:" + DependencyInjection.ConnectionStringName] =
                "Host=localhost;Port=5433;Database=eventticket;Username=eventticket;Password=unused",

            // A key is what puts the real client and its resilience pipeline in the
            // container; without one the assists register as disabled and there is no
            // pipeline left to validate.
            ["Ai:ApiKey"] = "not-a-real-key"
        };

        foreach (var (key, value) in aiSettings)
        {
            settings["Ai:" + key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IStartupValidator>().Validate();
    }

    [Fact]
    public void The_shipped_assist_settings_start()
    {
        ValidateStartupWith();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void Every_retry_count_AiOptions_accepts_starts(int retries)
    {
        // Not a restatement of the Range attribute: each of these has to survive the
        // resilience handler's own validation as well, and that is the half that broke.
        ValidateStartupWith((nameof(AiOptions.MaxRetryAttempts), retries.ToString()));
    }

    [Fact]
    public void A_retry_count_of_zero_is_refused_in_the_name_of_the_setting_that_carries_it()
    {
        // Zero is the natural way to write "do not retry", and the resilience handler
        // underneath will not take it. It never could - but until AiOptions said so, the
        // only complaint came from the handler, worded in its own vocabulary:
        //
        //     MaxRetryAttempts: The field IAiService-standard.Retry.MaxRetryAttempts
        //     must be between 1 and 2147483647
        //
        // which names no setting anybody can edit and no file it lives in. Startup still
        // stops either way; what this pins is that the operator is now also told which
        // AiOptions value is wrong and what it is allowed to be.
        var exception = Assert.Throws<AggregateException>(
            () => ValidateStartupWith((nameof(AiOptions.MaxRetryAttempts), "0")));

        var fromAiOptions = Assert.Single(
            exception.InnerExceptions.OfType<OptionsValidationException>(),
            failure => failure.Message.Contains(nameof(AiOptions), StringComparison.Ordinal));

        Assert.Contains(nameof(AiOptions.MaxRetryAttempts), fromAiOptions.Message, StringComparison.Ordinal);
        Assert.Contains("between 1 and 5", fromAiOptions.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_two_budgets_keep_the_shape_ADR_0502_chose()
    {
        var options = new AiOptions();

        // Room for a second attempt at all. A total budget at or below the attempt budget
        // would make MaxRetryAttempts a lie: the retry could never start.
        Assert.True(
            options.TotalTimeoutSeconds > options.AttemptTimeoutSeconds,
            "the total budget must leave something for a retry to start in");

        // And not room for two full ones. This is the half ADR-0502 argued for and ADR-0504
        // keeps: a first attempt that burns its whole deadline must not double the wait, so
        // the organizer is told it failed and clicks Try again themselves.
        Assert.True(
            options.TotalTimeoutSeconds < options.AttemptTimeoutSeconds * 2,
            "a slow first attempt must not be allowed to double the organizer's wait");
    }
}
