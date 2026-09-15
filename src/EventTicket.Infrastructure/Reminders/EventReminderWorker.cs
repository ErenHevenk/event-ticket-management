using EventTicket.Application.Features.Events.Commands.SendDueEventReminders;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventTicket.Infrastructure.Reminders;

/// <summary>
/// The first thing in this application that runs without a request (ADR-0213): on a timer, it
/// sends <see cref="SendDueEventRemindersCommand"/> in a scope of its own, and the handler does
/// the deciding. Nothing about reminders lives here but "when to ask".
///
/// It looks once as soon as the host has started - after <c>InitialiseDatabaseAsync</c> has
/// migrated, since hosted services start inside <c>app.Run()</c> - and then every
/// <see cref="EventReminderOptions.PollInterval"/>.
/// </summary>
internal sealed class EventReminderWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<EventReminderOptions> options,
    ILogger<EventReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (!settings.Enabled)
        {
            logger.LogInformation("Event reminders are switched off (EventReminders:Enabled).");
            return;
        }

        using var timer = new PeriodicTimer(settings.PollInterval);

        try
        {
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping. Nothing half-done is left behind: a reminder is claimed
            // and committed before it is sent, one at a time.
        }
    }

    /// <summary>
    /// One look. A failure is logged and the next tick tries again - an exception escaping a
    /// BackgroundService stops the whole host by default, and a database that blinked must not
    /// take the API down with it.
    /// </summary>
    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();

            var claimed = await sender.Send(
                new SendDueEventRemindersCommand(settings.LeadTime),
                cancellationToken);

            if (claimed > 0)
            {
                logger.LogInformation("Sent {Count} event reminder(s).", claimed);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Checking for due event reminders failed; trying again in {PollInterval}.",
                settings.PollInterval);
        }
    }
}
