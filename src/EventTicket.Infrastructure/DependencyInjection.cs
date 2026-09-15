using EventTicket.Application.Common.Interfaces;
using EventTicket.Infrastructure.Ai;
using EventTicket.Infrastructure.Auth;
using EventTicket.Infrastructure.Captcha;
using EventTicket.Infrastructure.Email;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Infrastructure.RealTime;
using EventTicket.Infrastructure.Reminders;
using EventTicket.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventTicket.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Default";

    /// <summary>
    /// Registers every implementation of an Application interface. This is the only place
    /// that knows the database is PostgreSQL, that the live feed is SignalR, and that the
    /// assist provider speaks Gemini.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is missing. "
                + "Copy .env.example to .env and check appsettings.Development.json.");

        services.AddDbContext<ApplicationDbContext>(options => options
            .UseNpgsql(connectionString)
            // .NET properties stay PascalCase, PostgreSQL columns become snake_case. Without
            // this, every column would need double quotes in psql to be readable at all.
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<ApplicationDbContext>());

        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IQrCodeGenerator, QrCodeGenerator>();
        services.AddSingleton<ITicketNumberGenerator, TicketNumberGenerator>();
        services.AddScoped<IEventNotifier, SignalREventNotifier>();
        services.AddScoped<IRowLock, PostgresRowLock>();

        // JwtSigningKey itself is registered in Program.cs, next to where the same bytes
        // are resolved for JwtBearer validation - see the comment on JwtSigningKey.
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        services.AddAiIntegration(configuration);
        services.AddCaptchaVerification(configuration);

        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName));
        services.AddSingleton<IEmailSender, FileEmailSender>();
        services.AddSingleton<IAppUrlProvider, AppUrlProvider>();

        // ADR-0213. Validated at startup, so a zero or negative interval is a refusal to start
        // rather than a PeriodicTimer throwing from inside a background thread later.
        services.AddOptions<EventReminderOptions>()
            .Bind(configuration.GetSection(EventReminderOptions.SectionName))
            .Validate(
                reminders => reminders.LeadTime > TimeSpan.Zero && reminders.PollInterval > TimeSpan.Zero,
                "EventReminders:LeadTime and EventReminders:PollInterval must both be positive.")
            .ValidateOnStart();
        services.AddHostedService<EventReminderWorker>();

        return services;
    }

    private static IServiceCollection AddAiIntegration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection(AiOptions.SectionName);

        services.AddOptions<AiOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var options = section.Get<AiOptions>() ?? new AiOptions();

        if (!options.IsConfigured)
        {
            // No key, no feature - but still a registered IAiService, so every handler that
            // depends on it resolves and the application starts and runs normally.
            services.AddSingleton<IAiService, DisabledAiService>();
            return services;
        }

        services.AddHttpClient<IAiService, GeminiAiService>(client =>
            {
                client.BaseAddress = new Uri(options.BaseUrl);
                client.DefaultRequestHeaders.Add("x-goog-api-key", options.ApiKey);

                // The resilience pipeline below owns the deadlines. This one is only a
                // backstop, so it sits above the total budget rather than competing with it.
                client.Timeout = TimeSpan.FromSeconds(options.TotalTimeoutSeconds + 5);
            })
            .AddStandardResilienceHandler(resilience =>
            {
                // Deadline for one attempt.
                resilience.AttemptTimeout.Timeout = TimeSpan.FromSeconds(options.AttemptTimeoutSeconds);

                // Hard ceiling across all attempts. Nothing an organizer clicks can hold a
                // request thread for longer than this.
                resilience.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(options.TotalTimeoutSeconds);

                resilience.Retry.MaxRetryAttempts = options.MaxRetryAttempts;

                // The handler requires a sampling window of at least twice the attempt
                // timeout; keep the default unless a long attempt timeout forces it wider.
                resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(
                    Math.Max(30, options.AttemptTimeoutSeconds * 2));
            });

        return services;
    }

    /// <summary>
    /// Registers <see cref="ICaptchaVerifier"/> - a no-op today (ADR-0311), the same
    /// "always a real implementation of the off state" shape <see cref="AddAiIntegration"/>
    /// uses. No real provider exists to switch to yet, so unlike that method this has only
    /// one branch - it is here so a future provider has one place to add its own.
    /// </summary>
    private static IServiceCollection AddCaptchaVerification(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<CaptchaOptions>()
            .Bind(configuration.GetSection(CaptchaOptions.SectionName));

        services.AddSingleton<ICaptchaVerifier, NoopCaptchaVerifier>();

        return services;
    }
}
