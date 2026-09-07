using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

/// <summary>
/// The row lock itself needs real PostgreSQL to prove - see docs/TESTING.md. What is provable
/// here, against the in-memory provider, is that the handler counts correctly and refuses for
/// the right reason once it has the lock.
/// </summary>
public class RegisterForEventCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Issues_a_ticket_when_the_event_is_open_and_a_seat_is_free()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        var result = await handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None);

        Assert.Equal(EventId, result.EventId);
        Assert.Equal(TicketStatus.Active, result.Status);
        Assert.Equal("Software", result.EventCategory);
        Assert.StartsWith("EVT-", result.TicketNumber);
        Assert.Equal("Pat Participant", result.AttendeeName);
        Assert.StartsWith("data:image/png;base64,", result.QrCodeImage);

        var stored = Assert.Single(context.Tickets);
        Assert.Equal(ParticipantId, stored.UserId);
        Assert.False(string.IsNullOrWhiteSpace(stored.QrToken));
    }

    [Fact]
    public async Task Refuses_registration_when_the_profile_is_incomplete()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var participant = context.Users.Single(user => user.Id == ParticipantId);
        participant.DateOfBirth = null;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None));

        Assert.Equal("Complete your profile before registering for an event.", exception.Message);
        Assert.Empty(context.Tickets);
    }

    [Fact]
    public async Task Refuses_registration_once_capacity_is_full()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None));

        Assert.Single(context.Tickets);

        // register-button.ts reads this exact string to decide whether to offer the waitlist
        // instead of a generic refusal - see FULLY_BOOKED_DETAIL. Nothing else ties the two
        // together, so reword the message here and the Angular offer silently stops appearing.
        Assert.Equal("This event is fully booked.", exception.Message);
    }

    [Fact]
    public async Task A_cancelled_ticket_does_not_count_against_capacity()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = Guid.CreateVersion7(),
            TicketNumber = "EVT-2026-000001",
            QrToken = "existing-cancelled-token",
            Status = TicketStatus.Cancelled,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = await handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None);

        Assert.Equal(TicketStatus.Active, result.Status);
    }

    [Fact]
    public async Task Refuses_a_second_registration_for_the_same_event()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = ParticipantId,
            TicketNumber = "EVT-2026-000001",
            QrToken = "already-registered-token",
            Status = TicketStatus.Active,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None));

        Assert.Single(context.Tickets);
    }

    [Fact]
    public async Task Registering_again_after_cancelling_is_allowed()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = ParticipantId,
            TicketNumber = "EVT-2026-000001",
            QrToken = "handed-back-token",
            Status = TicketStatus.Cancelled,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = await handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None);

        Assert.Equal(TicketStatus.Active, result.Status);
        Assert.Equal(2, context.Tickets.Count());
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Completed)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Refuses_registration_when_the_event_is_not_published(EventStatus status)
    {
        await using var context = Arrange(status, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None));

        Assert.Empty(context.Tickets);
    }

    [Fact]
    public async Task Refuses_registration_once_the_window_has_closed()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 100, existingActiveTickets: 0,
            registrationEndDate: FakeClock.DefaultNow.AddDays(-1));
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None));
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new RegisterForEventCommand(Guid.CreateVersion7()), CancellationToken.None));
    }

    [Fact]
    public async Task Draws_again_when_the_ticket_number_is_already_taken()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = Guid.CreateVersion7(),
            TicketNumber = "EVT-2026-000001",
            QrToken = "someone-elses-token",
            Status = TicketStatus.Active,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // The generator draws the number already in use first, then a fresh one.
        var handler = HandlerFor(
            context, new FakeTicketNumberGenerator("EVT-2026-000001", "EVT-2026-000002"));

        var result = await handler.Handle(new RegisterForEventCommand(EventId), CancellationToken.None);

        Assert.Equal("EVT-2026-000002", result.TicketNumber);
    }

    [Fact]
    public async Task Gives_up_after_exhausting_its_attempts_at_a_unique_ticket_number()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 100, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = Guid.CreateVersion7(),
            TicketNumber = "EVT-2026-000001",
            QrToken = "someone-elses-token",
            Status = TicketStatus.Active,
            CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // A single value repeats forever, so every draw collides with the seeded ticket.
        var handler = HandlerFor(context, new FakeTicketNumberGenerator("EVT-2026-000001"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
            new RegisterForEventCommand(EventId), CancellationToken.None));
    }

    // --- the capacity check is serialized, not only made ---------------------------------

    [Fact]
    public async Task Registering_takes_the_lock_on_the_event_and_commits_it()
    {
        // ADR-0300's guarantee, asserted rather than assumed. The fake used to be a no-op,
        // so nothing here noticed whether the handler asked for the lock at all; folding the
        // two locks into one counting fake is what makes this cheap to say.
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var rowLock = new FakeRowLock();

        await HandlerFor(context, rowLock: rowLock)
            .Handle(new RegisterForEventCommand(EventId), CancellationToken.None);

        Assert.Equal(EventId, Assert.Single(rowLock.LockedEvents));
        Assert.Empty(rowLock.LockedVenues);
        Assert.Equal(1, rowLock.Commits);
    }

    [Fact]
    public async Task A_refused_registration_holds_the_lock_but_never_commits_it()
    {
        // Not committing is what rolls the transaction back, so a refusal must not commit.
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var rowLock = new FakeRowLock();

        await Assert.ThrowsAsync<ConflictException>(() =>
            HandlerFor(context, rowLock: rowLock)
                .Handle(new RegisterForEventCommand(EventId), CancellationToken.None));

        Assert.Single(rowLock.LockedEvents);
        Assert.Equal(0, rowLock.Commits);
    }

    // --- the audit trail -------------------------------------------------------------------

    [Fact]
    public async Task Records_the_registration_in_the_audit_trail()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var auditTrail = new AuditTrail();

        var result = await HandlerFor(context, auditTrail: auditTrail)
            .Handle(new RegisterForEventCommand(EventId), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("TicketRegistered", recorded.Action);
        Assert.Equal("Ticket", recorded.EntityName);
        Assert.Equal(result.Id, recorded.EntityId);
    }

    [Fact]
    public async Task Records_nothing_when_registration_is_refused()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() =>
            HandlerFor(context, auditTrail: auditTrail)
                .Handle(new RegisterForEventCommand(EventId), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    // --- the confirmation email -------------------------------------------------------------

    [Fact]
    public async Task Emails_the_registrant_a_link_to_their_new_ticket()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var emailSender = Substitute.For<IEmailSender>();

        var result = await HandlerFor(context, emailSender: emailSender)
            .Handle(new RegisterForEventCommand(EventId), CancellationToken.None);

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "participant@eventticket.local"
                && message.Body.Contains(result.TicketNumber)
                && message.Body.Contains($"http://localhost:4200/tickets/{result.Id}")
                // Not the waitlist-promotion wording - direct registration is not a promotion.
                && !message.Body.Contains("waitlist")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Sends_no_email_when_registration_is_refused()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var emailSender = Substitute.For<IEmailSender>();

        await Assert.ThrowsAsync<ConflictException>(() =>
            HandlerFor(context, emailSender: emailSender)
                .Handle(new RegisterForEventCommand(EventId), CancellationToken.None));

        await emailSender.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    // -----------------------------------------------------------------------------------

    private static RegisterForEventCommandHandler HandlerFor(
        ApplicationDbContext context,
        FakeTicketNumberGenerator? ticketNumberGenerator = null,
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
            new FakeQrCodeGenerator(),
            ticketNumberGenerator ?? new FakeTicketNumberGenerator(),
            auditTrail ?? new AuditTrail(),
            emailSender ?? Substitute.For<IEmailSender>(),
            appUrls);
    }

    private static ApplicationDbContext Arrange(
        EventStatus eventStatus,
        int capacity,
        int existingActiveTickets,
        DateTimeOffset? registrationEndDate = null)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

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
                CreatedDate = now,
                // Complete on purpose: every test in this file is about capacity, status and
                // the lock, not the #76 gate - that gets its own arrange below.
                DateOfBirth = new DateOnly(1995, 6, 1),
                Gender = Gender.PreferNotToSay,
                Nationality = Nationality.Turkiye,
                NationalIdNumber = "12345678901",
            },
            new User
            {
                Id = OrganizerId,
                Name = "Olivia Organizer",
                Email = "organizer@eventticket.local",
                PasswordHash = "hash",
                Role = UserRole.Organizer,
                CreatedDate = now
            });

        context.Venues.Add(new Venue
        {
            Id = venueId,
            Name = "Main Auditorium",
            Address = "Somewhere",
            City = "Istanbul",
            Capacity = 500
        });

        context.Categories.Add(new Category { Id = categoryId, Name = "Software" });

        context.Events.Add(new Event
        {
            Id = EventId,
            OrganizerId = OrganizerId,
            VenueId = venueId,
            CategoryId = categoryId,
            Title = "Angular and .NET Meetup",
            Capacity = capacity,
            Status = eventStatus,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(10).AddHours(4),
            RegistrationStartDate = now.AddDays(-10),
            RegistrationEndDate = registrationEndDate ?? now.AddDays(5),
            CreatedDate = now.AddDays(-20)
        });

        for (var i = 0; i < existingActiveTickets; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventId,
                UserId = Guid.CreateVersion7(),
                TicketNumber = $"EVT-2026-{i:D6}",
                QrToken = $"seed-token-{i}",
                Status = TicketStatus.Active,
                CreatedDate = now
            });
        }

        context.SaveChanges();

        // Nothing tracked from the arrange step, so the handler reads the way it would in a
        // fresh request rather than from a warm change tracker.
        context.ChangeTracker.Clear();

        return context;
    }
}
