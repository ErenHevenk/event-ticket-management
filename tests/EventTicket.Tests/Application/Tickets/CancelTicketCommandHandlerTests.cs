using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Tickets.Commands.CancelTicket;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

public class CancelTicketCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OtherUserId = Guid.CreateVersion7();
    private static readonly Guid TicketId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Cancels_an_active_ticket()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var handler = HandlerFor(context);

        await handler.Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        var stored = Assert.Single(context.Tickets);
        Assert.Equal(TicketStatus.Cancelled, stored.Status);
    }

    [Fact]
    public async Task Refuses_to_cancel_a_ticket_that_was_already_checked_in()
    {
        await using var context = Arrange(TicketStatus.CheckedIn, ownerId: ParticipantId);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new CancelTicketCommand(TicketId), CancellationToken.None));

        Assert.Equal(TicketStatus.CheckedIn, Assert.Single(context.Tickets).Status);
    }

    [Fact]
    public async Task Refuses_to_cancel_a_ticket_that_is_already_cancelled()
    {
        await using var context = Arrange(TicketStatus.Cancelled, ownerId: ParticipantId);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new CancelTicketCommand(TicketId), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_to_cancel_somebody_elses_ticket()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: OtherUserId);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => handler.Handle(new CancelTicketCommand(TicketId), CancellationToken.None));

        Assert.Equal(TicketStatus.Active, Assert.Single(context.Tickets).Status);
    }

    [Fact]
    public async Task Reports_an_unknown_ticket_as_not_found()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new CancelTicketCommand(Guid.CreateVersion7()), CancellationToken.None));
    }

    // --- the audit trail -------------------------------------------------------------------

    [Fact]
    public async Task Records_the_cancellation_in_the_audit_trail()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var auditTrail = new AuditTrail();

        await HandlerFor(context, auditTrail: auditTrail)
            .Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("TicketCancelled", recorded.Action);
        Assert.Equal("Ticket", recorded.EntityName);
        Assert.Equal(TicketId, recorded.EntityId);
    }

    [Fact]
    public async Task Records_nothing_when_the_cancellation_is_refused()
    {
        await using var context = Arrange(TicketStatus.CheckedIn, ownerId: ParticipantId);
        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context, auditTrail: auditTrail)
            .Handle(new CancelTicketCommand(TicketId), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    // --- promoting the waitlist on cancel -------------------------------------------------

    [Fact]
    public async Task Cancelling_with_an_empty_waitlist_behaves_exactly_as_before()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var rowLock = new FakeRowLock();

        await HandlerFor(context, rowLock: rowLock)
            .Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        Assert.Equal(TicketStatus.Cancelled, Assert.Single(context.Tickets).Status);
        Assert.Empty(context.WaitlistEntries);
        Assert.Equal(EventId, Assert.Single(rowLock.LockedEvents));
        Assert.Equal(1, rowLock.Commits);
    }

    [Fact]
    public async Task Cancelling_promotes_the_oldest_waiting_participant()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var firstInLineId = Guid.CreateVersion7();
        var secondInLineId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User
            {
                Id = firstInLineId, Name = "Wanda Waiting", Email = "wanda@eventticket.local",
                PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
            },
            new User
            {
                Id = secondInLineId, Name = "Sam Second", Email = "sam@eventticket.local",
                PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
            });
        context.WaitlistEntries.AddRange(
            new WaitlistEntry
            {
                EventId = EventId, UserId = firstInLineId,
                CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
            },
            new WaitlistEntry
            {
                EventId = EventId, UserId = secondInLineId,
                CreatedDate = FakeClock.DefaultNow.AddMinutes(-5)
            });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await HandlerFor(context).Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        var remainingEntry = Assert.Single(context.WaitlistEntries);
        Assert.Equal(secondInLineId, remainingEntry.UserId);

        var promotedTicket = Assert.Single(context.Tickets, t => t.UserId == firstInLineId);
        Assert.Equal(TicketStatus.Active, promotedTicket.Status);
        Assert.Equal(EventId, promotedTicket.EventId);
        Assert.Equal(0m, promotedTicket.PricePaid);
    }

    [Fact]
    public async Task A_promoted_ticket_snapshots_the_events_current_price()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId, price: 250m);
        var waitingId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = waitingId, Name = "Wanda Waiting", Email = "wanda@eventticket.local",
            PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
        });
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = waitingId, CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await HandlerFor(context).Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        var promotedTicket = Assert.Single(context.Tickets, t => t.UserId == waitingId);
        Assert.Equal(250m, promotedTicket.PricePaid);
    }

    [Fact]
    public async Task Promotion_passes_over_a_waiter_who_is_already_at_the_personal_cap()
    {
        // Rule 5's replacement is enforced at registration, and this is the other door that
        // issues a ticket. Before it was asked here, the seat went to the head of the queue
        // regardless and handed them an eleventh ticket - the unique index that used to make
        // that impossible was dropped when the rule became "at most ten" (ADR-0306).
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var cappedId = Guid.CreateVersion7();
        var nextInLineId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User
            {
                Id = cappedId, Name = "Cara Capped", Email = "cara@eventticket.local",
                PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
            },
            new User
            {
                Id = nextInLineId, Name = "Nils Next", Email = "nils@eventticket.local",
                PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
            });

        // Waiting since before the other, so FIFO alone would pick them.
        context.WaitlistEntries.AddRange(
            new WaitlistEntry
            {
                EventId = EventId, UserId = cappedId,
                CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
            },
            new WaitlistEntry
            {
                EventId = EventId, UserId = nextInLineId,
                CreatedDate = FakeClock.DefaultNow.AddMinutes(-5)
            });

        for (var i = 0; i < TicketRules.MaxTicketsPerPersonPerEvent; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId, UserId = cappedId,
                TicketNumber = $"EVT-2026-71000{i}", QrToken = $"capped-{i}",
                Status = TicketStatus.Active, CreatedDate = FakeClock.DefaultNow
            });
        }

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await HandlerFor(context).Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        Assert.Equal(
            TicketRules.MaxTicketsPerPersonPerEvent,
            context.Tickets.Count(t => t.UserId == cappedId && t.Status != TicketStatus.Cancelled));

        var promotedTicket = Assert.Single(context.Tickets, t => t.UserId == nextInLineId);
        Assert.Equal(TicketStatus.Active, promotedTicket.Status);

        // Passed over, not dropped - they keep their place for when they hand a ticket back.
        var remainingEntry = Assert.Single(context.WaitlistEntries);
        Assert.Equal(cappedId, remainingEntry.UserId);
    }

    [Fact]
    public async Task Nobody_is_promoted_when_every_waiter_is_at_the_personal_cap()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var cappedId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = cappedId, Name = "Cara Capped", Email = "cara@eventticket.local",
            PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
        });
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = cappedId, CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
        });

        for (var i = 0; i < TicketRules.MaxTicketsPerPersonPerEvent; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId, UserId = cappedId,
                TicketNumber = $"EVT-2026-72000{i}", QrToken = $"all-capped-{i}",
                Status = TicketStatus.Active, CreatedDate = FakeClock.DefaultNow
            });
        }

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await HandlerFor(context).Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        Assert.Equal(
            TicketRules.MaxTicketsPerPersonPerEvent,
            context.Tickets.Count(t => t.UserId == cappedId && t.Status != TicketStatus.Cancelled));
        Assert.Single(context.WaitlistEntries);
    }

    [Fact]
    public async Task A_cancelled_ticket_does_not_keep_a_waiter_from_being_promoted()
    {
        // The cap counts seats still held, so a waiter with ten *cancelled* tickets is not at
        // it. Guards the boundary from the other side: a fix that counted every row rather
        // than the active ones would pass the two tests above and fail this.
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var waiterId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = waiterId, Name = "Wanda Waiting", Email = "wanda@eventticket.local",
            PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
        });
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = waiterId, CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
        });

        for (var i = 0; i < TicketRules.MaxTicketsPerPersonPerEvent; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId, UserId = waiterId,
                TicketNumber = $"EVT-2026-73000{i}", QrToken = $"handed-back-{i}",
                Status = TicketStatus.Cancelled, CreatedDate = FakeClock.DefaultNow
            });
        }

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await HandlerFor(context).Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        Assert.Single(context.Tickets, t => t.UserId == waiterId && t.Status == TicketStatus.Active);
        Assert.Empty(context.WaitlistEntries);
    }

    [Fact]
    public async Task A_refused_cancel_never_touches_the_lock_or_the_waitlist()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: OtherUserId);
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = Guid.CreateVersion7(), CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var rowLock = new FakeRowLock();

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            HandlerFor(context, rowLock: rowLock)
                .Handle(new CancelTicketCommand(TicketId), CancellationToken.None));

        Assert.Empty(rowLock.LockedEvents);
        Assert.Single(context.WaitlistEntries);
    }

    [Theory]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Completed)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Cancelling_does_not_promote_into_an_event_no_longer_taking_registrations(
        EventStatus eventStatus)
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId, eventStatus);
        var waitingId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = waitingId, Name = "Wanda Waiting", Email = "wanda@eventticket.local",
            PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
        });
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = waitingId, CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await HandlerFor(context).Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        Assert.Equal(TicketStatus.Cancelled, Assert.Single(context.Tickets).Status);
        Assert.Single(context.WaitlistEntries);
        Assert.DoesNotContain(context.Tickets, ticket => ticket.UserId == waitingId);
    }

    [Fact]
    public async Task Cancelling_does_not_promote_once_the_registration_window_has_closed()
    {
        await using var context = Arrange(
            TicketStatus.Active, ownerId: ParticipantId, EventStatus.Published,
            registrationEndDate: FakeClock.DefaultNow.AddDays(-1));
        var waitingId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = waitingId, Name = "Wanda Waiting", Email = "wanda@eventticket.local",
            PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
        });
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = waitingId, CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await HandlerFor(context).Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        Assert.Equal(TicketStatus.Cancelled, Assert.Single(context.Tickets).Status);
        Assert.Single(context.WaitlistEntries);
        Assert.DoesNotContain(context.Tickets, ticket => ticket.UserId == waitingId);
    }

    // --- the confirmation email -------------------------------------------------------------

    [Fact]
    public async Task Emails_the_promoted_participant_a_link_to_their_new_ticket()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var waitingId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = waitingId, Name = "Wanda Waiting", Email = "wanda@eventticket.local",
            PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = FakeClock.DefaultNow
        });
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = waitingId, CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var emailSender = Substitute.For<IEmailSender>();

        await HandlerFor(context, emailSender: emailSender)
            .Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        var promotedTicket = Assert.Single(context.Tickets, t => t.UserId == waitingId);

        // Not the same email registration sends - somebody who was queued needs to be told
        // why a ticket suddenly exists, not just handed a link (TicketConfirmationEmail).
        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "wanda@eventticket.local"
                && message.Body.Contains("waitlist")
                && message.Body.Contains(promotedTicket.TicketNumber)
                && message.Body.Contains($"http://localhost:4200/tickets/{promotedTicket.Id}")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Sends_no_email_when_the_waitlist_is_empty()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var emailSender = Substitute.For<IEmailSender>();

        await HandlerFor(context, emailSender: emailSender)
            .Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        await emailSender.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Sends_no_email_when_the_cancellation_is_refused()
    {
        await using var context = Arrange(TicketStatus.CheckedIn, ownerId: ParticipantId);
        var emailSender = Substitute.For<IEmailSender>();

        await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context, emailSender: emailSender)
            .Handle(new CancelTicketCommand(TicketId), CancellationToken.None));

        await emailSender.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    // -----------------------------------------------------------------------------------

    private static CancelTicketCommandHandler HandlerFor(
        ApplicationDbContext context,
        FakeRowLock? rowLock = null,
        AuditTrail? auditTrail = null,
        IEmailSender? emailSender = null)
    {
        var appUrls = Substitute.For<IAppUrlProvider>();
        appUrls.FrontendBaseUrl.Returns("http://localhost:4200");

        return new(context,
            new FakeCurrentUser(ParticipantId, UserRole.Participant),
            new FakeClock(),
            rowLock ?? new FakeRowLock(),
            new FakeTicketNumberGenerator(),
            auditTrail ?? new AuditTrail(),
            emailSender ?? Substitute.For<IEmailSender>(),
            appUrls);
    }

    private static ApplicationDbContext Arrange(
        TicketStatus status,
        Guid ownerId,
        EventStatus eventStatus = EventStatus.Published,
        DateTimeOffset? registrationEndDate = null,
        decimal price = 0m)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User
            {
                Id = ParticipantId,
                Name = "Pat Participant",
                Email = "participant@eventticket.local",
                PasswordHash = "hash",
                Role = UserRole.Participant,
                CreatedDate = now
            },
            new User
            {
                Id = organizerId,
                Name = "Olivia Organizer",
                Email = "organizer@eventticket.local",
                PasswordHash = "hash",
                Role = UserRole.Organizer,
                CreatedDate = now
            });

        if (ownerId == OtherUserId)
        {
            context.Users.Add(new User
            {
                Id = OtherUserId,
                Name = "Owen Other",
                Email = "owen@eventticket.local",
                PasswordHash = "hash",
                Role = UserRole.Participant,
                CreatedDate = now
            });
        }

        context.Venues.Add(new Venue
        {
            Id = venueId,
            Name = "Main Auditorium",
            Address = "Somewhere",
            City = "İstanbul",
            Capacity = 500
        });

        context.Categories.Add(new Category { Id = categoryId, Name = "Software" });

        context.Events.Add(new Event
        {
            Id = EventId,
            OrganizerId = organizerId,
            VenueId = venueId,
            CategoryId = categoryId,
            Title = "Angular and .NET Meetup",
            CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
            PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
            Capacity = 100,
            Price = price,
            Status = eventStatus,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(10).AddHours(4),
            RegistrationStartDate = now.AddDays(-10),
            RegistrationEndDate = registrationEndDate ?? now.AddDays(5),
            CreatedDate = now.AddDays(-20)
        });

        context.Tickets.Add(new Ticket
        {
            Id = TicketId,
            EventId = EventId,
            UserId = ownerId,
            TicketNumber = "EVT-2026-000001",
            QrToken = "qr-token-000001",
            Status = status,
            CreatedDate = now
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
