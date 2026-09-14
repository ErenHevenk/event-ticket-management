using EventTicket.Application.Features.Events.Commands.SendDueEventReminders;
using EventTicket.Infrastructure.Reminders;
using EventTicket.Tests.TestSupport;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace EventTicket.Tests.Infrastructure.Reminders;

/// <summary>
/// The scheduler only decides when to ask (ADR-0213). What these pin is the part that would
/// hurt the whole API if it were wrong: a failing look must not escape a BackgroundService.
/// </summary>
public class EventReminderWorkerTests
{
    private readonly ISender sender = Substitute.For<ISender>();
    private readonly FakeLogger<EventReminderWorker> logger = new();

    [Fact]
    public async Task Asks_with_the_lead_time_it_was_configured_with()
    {
        var worker = WorkerWith(new EventReminderOptions { LeadTime = TimeSpan.FromHours(6) });

        await worker.RunOnceAsync(CancellationToken.None);

        await sender.Received(1).Send(
            Arg.Is<SendDueEventRemindersCommand>(command => command.LeadTime == TimeSpan.FromHours(6)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_look_that_fails_is_logged_rather_than_taking_the_host_down()
    {
        sender
            .Send(Arg.Any<SendDueEventRemindersCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("database blinked"));
        var worker = WorkerWith(new EventReminderOptions());

        var exception = await Record.ExceptionAsync(() => worker.RunOnceAsync(CancellationToken.None));

        Assert.Null(exception);
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Switched_off_it_never_asks()
    {
        var worker = WorkerWith(new EventReminderOptions { Enabled = false });

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!;
        await worker.StopAsync(CancellationToken.None);

        await sender.DidNotReceiveWithAnyArgs().Send(default(SendDueEventRemindersCommand)!, default);
    }

    [Fact]
    public async Task Switched_on_it_looks_as_soon_as_it_starts()
    {
        var looked = new TaskCompletionSource();
        sender
            .Send(Arg.Any<SendDueEventRemindersCommand>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                looked.TrySetResult();
                return Task.FromResult(0);
            });
        var worker = WorkerWith(new EventReminderOptions { PollInterval = TimeSpan.FromHours(1) });

        await worker.StartAsync(CancellationToken.None);
        var first = await Task.WhenAny(looked.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        await worker.StopAsync(CancellationToken.None);

        Assert.Same(looked.Task, first);
    }

    private EventReminderWorker WorkerWith(EventReminderOptions options)
    {
        var services = new ServiceCollection();
        services.AddSingleton(sender);

        return new EventReminderWorker(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Options.Create(options),
            logger);
    }
}
