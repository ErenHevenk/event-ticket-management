using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Commands.SendDueEventReminders;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// ADR-0213. The in-memory provider enforces no unique index, so the at-most-once guarantee
/// under a race is not what these pin - that was watched against PostgreSQL (docs/TESTING.md).
/// What these pin is what the handler itself decides: who is due, what they are told, and that
/// a second look finds the first one's rows.
/// </summary>
public class SendDueEventRemindersCommandHandlerTests
{
    private static readonly DateTimeOffset Now = EventWorld.Now;
    private static readonly TimeSpan Lead = EventReminderRules.DefaultLeadTime;

    private static readonly Guid FriendId = Guid.CreateVersion7();

    private readonly IEmailSender emailSender = Substitute.For<IEmailSender>();
    private readonly FakeLogger<SendDueEventRemindersCommandHandler> logger = new();

    [Fact]
    public async Task One_email_per_account_listing_every_ticket_it_holds()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(20));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000002");
        SeedTicket(context, @event, FriendId, "EVT-2026-000003");

        var claimed = await Handle(context);

        Assert.Equal(2, claimed);
        await emailSender.Received(2).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "participant@eventticket.local"
                && message.Body.Contains("EVT-2026-000001")
                && message.Body.Contains("EVT-2026-000002")
                && !message.Body.Contains("EVT-2026-000003")),
            Arg.Any<CancellationToken>());
        Assert.Equal(2, context.EventReminders.Count());
    }

    [Fact]
    public async Task Nothing_before_the_window_opens()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: Lead + TimeSpan.FromMinutes(1));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        Assert.Equal(0, await Handle(context));
        await emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task Exactly_a_lead_time_away_is_already_due()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: Lead);
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        Assert.Equal(1, await Handle(context));
    }

    [Fact]
    public async Task Nothing_once_the_event_has_started()
    {
        await using var context = Arrange();
        var started = SeedEvent(context, startsIn: TimeSpan.FromMinutes(-1));
        var startingNow = SeedEvent(context, startsIn: TimeSpan.Zero);
        SeedTicket(context, started, EventWorld.ParticipantId, "EVT-2026-000001");
        SeedTicket(context, startingNow, EventWorld.ParticipantId, "EVT-2026-000002");

        Assert.Equal(0, await Handle(context));
        await emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.PendingApproval)]
    [InlineData(EventStatus.Cancelled)]
    [InlineData(EventStatus.Completed)]
    public async Task Nothing_for_an_event_that_is_not_going_ahead(EventStatus status)
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(3), status: status);
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        Assert.Equal(0, await Handle(context));
        await emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task Closing_registration_does_not_stop_the_reminder()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(3), status: EventStatus.RegistrationClosed);
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        Assert.Equal(1, await Handle(context));
    }

    [Fact]
    public async Task A_cancelled_ticket_is_neither_reminded_nor_listed()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(3));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001", TicketStatus.Cancelled);
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000002", TicketStatus.CheckedIn);
        SeedTicket(context, @event, FriendId, "EVT-2026-000003", TicketStatus.Cancelled);

        Assert.Equal(1, await Handle(context));

        // A checked-in ticket still holds its seat, as it does everywhere else; the account
        // whose only ticket was handed back hears nothing.
        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "participant@eventticket.local"
                && message.Body.Contains("EVT-2026-000002")
                && !message.Body.Contains("EVT-2026-000001")),
            Arg.Any<CancellationToken>());
        await emailSender.DidNotReceive().SendAsync(
            Arg.Is<EmailMessage>(message => message.To == "friend@eventticket.local"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_second_look_sends_nothing_again()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(20));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        Assert.Equal(1, await Handle(context));
        context.ChangeTracker.Clear();
        Assert.Equal(0, await Handle(context, now: Now.AddMinutes(5)));

        await emailSender.Received(1).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        Assert.Equal(1, context.EventReminders.Count());
    }

    [Fact]
    public async Task A_rescheduled_event_is_reminded_again_about_its_new_start()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(20));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        await Handle(context);
        context.ChangeTracker.Clear();

        // The organizer moves it two hours later - still inside the window, so the only thing
        // that makes this a new reminder is the start date being part of the key.
        var moved = context.Events.Single(e => e.Id == @event.Id);
        moved.StartDate = moved.StartDate.AddHours(2);
        moved.EndDate = moved.EndDate.AddHours(2);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.Equal(1, await Handle(context, now: Now.AddMinutes(5)));

        await emailSender.Received(2).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        Assert.Equal(2, context.EventReminders.Count());
    }

    /// <summary>
    /// Decided with the product owner: a late buyer is reminded at once, not skipped, even
    /// though their ticket email has only just arrived.
    /// </summary>
    [Fact]
    public async Task Somebody_who_buys_inside_the_window_is_reminded_on_the_next_look()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(20));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        await Handle(context);
        context.ChangeTracker.Clear();

        SeedTicket(context, @event, FriendId, "EVT-2026-000002", createdDate: Now.AddHours(10));

        Assert.Equal(1, await Handle(context, now: Now.AddHours(10).AddMinutes(5)));

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message => message.To == "friend@eventticket.local"),
            Arg.Any<CancellationToken>());
        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message => message.To == "participant@eventticket.local"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failed_send_is_logged_does_not_stop_the_others_and_is_not_retried()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(20));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");
        SeedTicket(context, @event, FriendId, "EVT-2026-000002");

        emailSender
            .SendAsync(Arg.Is<EmailMessage>(message => message.To == "participant@eventticket.local"), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("transport down"));

        Assert.Equal(2, await Handle(context));

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message => message.To == "friend@eventticket.local"),
            Arg.Any<CancellationToken>());
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning);

        // At most once (ADR-0213): the row was committed before the send, so the next look
        // does not try the dead transport again.
        context.ChangeTracker.Clear();
        Assert.Equal(0, await Handle(context, now: Now.AddMinutes(5)));
        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message => message.To == "participant@eventticket.local"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_window_is_the_lead_time_it_is_given()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(5));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        Assert.Equal(0, await Handle(context, leadTime: TimeSpan.FromHours(4)));
        Assert.Equal(1, await Handle(context, leadTime: TimeSpan.FromHours(6)));
    }

    [Fact]
    public async Task The_email_says_where_and_when_in_Turkiye_time()
    {
        await using var context = Arrange();
        var @event = SeedEvent(context, startsIn: TimeSpan.FromHours(20));
        SeedTicket(context, @event, EventWorld.ParticipantId, "EVT-2026-000001");

        await Handle(context);

        // FakeClock's now is 12:00 UTC, so twenty hours on is 08:00 UTC - 11:00 in Türkiye.
        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.Subject == "Reminder: Angular and .NET Meetup starts Tue 16 Jun, 11:00"
                && message.Body.Contains("Tuesday 16 June 2026 at 11:00 (Türkiye time)")
                && message.Body.Contains("Main Auditorium")
                && message.Body.Contains("Teknopark Istanbul, Pendik")
                && message.Body.Contains($"http://localhost:4200/tickets/")),
            Arg.Any<CancellationToken>());
    }

    private async Task<int> Handle(
        ApplicationDbContext context,
        DateTimeOffset? now = null,
        TimeSpan? leadTime = null)
    {
        var appUrls = Substitute.For<IAppUrlProvider>();
        appUrls.FrontendBaseUrl.Returns("http://localhost:4200");

        var handler = new SendDueEventRemindersCommandHandler(
            context,
            new FakeClock(now ?? Now),
            emailSender,
            appUrls,
            logger);

        return await handler.Handle(new SendDueEventRemindersCommand(leadTime ?? Lead), CancellationToken.None);
    }

    private static ApplicationDbContext Arrange()
    {
        var context = EventWorld.Create();

        context.Users.Add(new User
        {
            Id = FriendId,
            Name = "Frankie Friend",
            Email = "friend@eventticket.local",
            PasswordHash = "hash",
            Role = UserRole.Participant,
            CreatedDate = Now
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }

    private static Event SeedEvent(
        ApplicationDbContext context,
        TimeSpan startsIn,
        EventStatus status = EventStatus.Published)
    {
        var @event = EventWorld.NewEvent(status: status);
        @event.StartDate = Now + startsIn;
        @event.EndDate = @event.StartDate.AddHours(4);
        @event.RegistrationStartDate = Now.AddDays(-10);
        @event.RegistrationEndDate = @event.StartDate;

        context.Seed(@event);
        return @event;
    }

    private static void SeedTicket(
        ApplicationDbContext context,
        Event @event,
        Guid userId,
        string ticketNumber,
        TicketStatus status = TicketStatus.Active,
        DateTimeOffset? createdDate = null)
    {
        context.Tickets.Add(new Ticket
        {
            EventId = @event.Id,
            UserId = userId,
            TicketNumber = ticketNumber,
            QrToken = $"token-{ticketNumber}",
            Status = status,
            CreatedDate = createdDate ?? Now.AddDays(-3)
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }
}
