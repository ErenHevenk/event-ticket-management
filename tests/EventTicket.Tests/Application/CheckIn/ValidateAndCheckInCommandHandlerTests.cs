using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.CheckIn;
using EventTicket.Application.Features.CheckIn.Commands.ValidateAndCheckIn;
using EventTicket.Application.Features.CheckIn.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventTicket.Tests.Application.CheckIn;

/// <summary>
/// The ways a door scan is refused, and the one way it goes through.
///
/// Each rejection differs from the accepted case by a single condition, so the refusal is
/// clearly that condition rather than something incidental to the setup.
/// </summary>
public class ValidateAndCheckInCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid StaffId = Guid.CreateVersion7();
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();
    private const string QrToken = "qr-token-000001";
    private const string TicketNumber = "EVT-2026-000001";

    [Fact]
    public async Task Admits_an_active_ticket_and_records_who_scanned_it()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var notifier = new FakeEventNotifier();
        var handler = HandlerFor(context, notifier);

        var result = await handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None);

        Assert.Equal(EventId, result.EventId);
        Assert.Equal(TicketNumber, result.TicketNumber);
        Assert.Equal("Pat Participant", result.ParticipantName);
        Assert.Equal(FakeClock.DefaultNow, result.CheckedInDate);

        var stored = Assert.Single(context.CheckIns);
        Assert.Equal(result.Id, stored.Id);
        Assert.Equal(StaffId, stored.CheckedInBy);

        var ticket = Assert.Single(context.Tickets);
        Assert.Equal(TicketStatus.CheckedIn, ticket.Status);

        Assert.Single(notifier.DashboardUpdates);
        Assert.Single(notifier.RecordedCheckIns);
        Assert.Equal(EventId, notifier.DashboardUpdates[0].EventId);

        var recorded = Assert.IsType<CheckInRecordedDto>(notifier.RecordedCheckIns[0].Payload);
        Assert.Equal("Pat Participant", recorded.ParticipantName);
    }

    [Fact]
    public async Task Accepts_the_human_readable_ticket_number_as_a_typed_fallback()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            new ValidateAndCheckInCommand($"  {TicketNumber}  "), CancellationToken.None);

        Assert.Equal(TicketNumber, result.TicketNumber);
        Assert.Single(context.CheckIns);
    }

    [Theory]
    [InlineData(EventStatus.Published)]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Completed)]
    public async Task Admits_while_the_event_is_on(EventStatus status)
    {
        await using var context = Arrange(status, TicketStatus.Active);
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None);

        Assert.Equal(TicketNumber, result.TicketNumber);
    }

    [Fact]
    public async Task Refuses_a_cancelled_ticket()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Cancelled);
        var notifier = new FakeEventNotifier();
        var handler = HandlerFor(context, notifier);

        var error = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None));

        Assert.Equal(CheckInErrorCodes.TicketCancelled, error.ErrorCode);
        Assert.Empty(context.CheckIns);
        Assert.Empty(notifier.RecordedCheckIns);
    }

    [Fact]
    public async Task Refuses_a_ticket_that_has_already_been_used()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.CheckedIn);
        var notifier = new FakeEventNotifier();
        var handler = HandlerFor(context, notifier);

        var error = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None));

        Assert.Equal(CheckInErrorCodes.TicketAlreadyCheckedIn, error.ErrorCode);
        Assert.Empty(context.CheckIns);
        Assert.Empty(notifier.RecordedCheckIns);
    }

    [Fact]
    public async Task A_second_scan_of_the_same_token_is_refused()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var handler = HandlerFor(context);

        await handler.Handle(new ValidateAndCheckInCommand(QrToken), CancellationToken.None);

        var error = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None));

        Assert.Equal(CheckInErrorCodes.TicketAlreadyCheckedIn, error.ErrorCode);
        Assert.Single(context.CheckIns);
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Refuses_when_the_event_is_not_admitting(EventStatus status)
    {
        await using var context = Arrange(status, TicketStatus.Active);
        var handler = HandlerFor(context);

        var error = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None));

        Assert.Equal(CheckInErrorCodes.EventNotAdmitting, error.ErrorCode);
        Assert.Empty(context.CheckIns);
    }

    [Fact]
    public async Task Surfaces_already_checked_in_when_concurrency_stops_the_write()
    {
        var options = OptionsForNewDatabase();
        Seed(options, EventStatus.Published, TicketStatus.Active);
        await using var context = new SaveChangesThrowsContext(
            options,
            new DbUpdateConcurrencyException("race"));
        var handler = HandlerFor(context);

        var error = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None));

        Assert.Equal(CheckInErrorCodes.TicketAlreadyCheckedIn, error.ErrorCode);
        Assert.Empty(context.CheckIns);
    }

    [Fact]
    public async Task Surfaces_already_checked_in_when_the_unique_index_stops_the_write()
    {
        var options = OptionsForNewDatabase();
        Seed(options, EventStatus.Published, TicketStatus.Active);
        await using var context = new SaveChangesThrowsContext(
            options,
            new DbUpdateException("unique", new FakePostgresUniqueViolation()));
        var handler = HandlerFor(context);

        var error = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None));

        Assert.Equal(CheckInErrorCodes.TicketAlreadyCheckedIn, error.ErrorCode);
        Assert.Empty(context.CheckIns);
    }

    [Fact]
    public async Task Reports_an_unknown_token_as_not_found()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new ValidateAndCheckInCommand("no-such-token"), CancellationToken.None));

        Assert.Empty(context.CheckIns);
    }

    [Fact]
    public async Task Admission_is_recorded()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var auditTrail = new AuditTrail();
        var handler = HandlerFor(context, auditTrail: auditTrail);

        var result = await handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("TicketCheckedIn", recorded.Action);
        Assert.Equal(nameof(EventTicket.Domain.Entities.CheckIn), recorded.EntityName);
        Assert.Equal(result.Id, recorded.EntityId);
    }

    [Fact]
    public async Task A_refused_scan_records_nothing()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Cancelled);
        var auditTrail = new AuditTrail();
        var handler = HandlerFor(context, auditTrail: auditTrail);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    [Fact]
    public async Task Refuses_a_participant_at_the_door()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var auditTrail = new AuditTrail();
        var handler = new ValidateAndCheckInCommandHandler(
            context,
            new FakeCurrentUser(ParticipantId, UserRole.Participant),
            new FakeClock(),
            new FakeEventNotifier(),
            auditTrail);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None));

        Assert.Empty(context.CheckIns);
        Assert.Empty(auditTrail.Entries);
    }

    [Fact]
    public async Task The_scanner_is_the_signed_in_staff_member_not_anybody_in_the_body()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var handler = HandlerFor(context);

        await handler.Handle(new ValidateAndCheckInCommand(QrToken), CancellationToken.None);

        var stored = Assert.Single(context.CheckIns);
        Assert.Equal(StaffId, stored.CheckedInBy);
        Assert.NotEqual(OrganizerId, stored.CheckedInBy);
        Assert.NotEqual(ParticipantId, stored.CheckedInBy);
    }

    [Fact]
    public async Task An_admin_may_scan_as_well_as_staff()
    {
        await using var context = Arrange(EventStatus.Published, TicketStatus.Active);
        var adminId = Guid.CreateVersion7();
        var handler = new ValidateAndCheckInCommandHandler(
            context,
            new FakeCurrentUser(adminId, UserRole.Admin),
            new FakeClock(),
            new FakeEventNotifier(),
            new AuditTrail());

        var result = await handler.Handle(
            new ValidateAndCheckInCommand(QrToken), CancellationToken.None);

        Assert.Equal(TicketNumber, result.TicketNumber);
        Assert.Equal(adminId, Assert.Single(context.CheckIns).CheckedInBy);
    }

    private static ValidateAndCheckInCommandHandler HandlerFor(
        ApplicationDbContext context,
        FakeEventNotifier? notifier = null,
        AuditTrail? auditTrail = null) =>
        new(context,
            new FakeCurrentUser(StaffId, UserRole.Staff),
            new FakeClock(),
            notifier ?? new FakeEventNotifier(),
            auditTrail ?? new AuditTrail());

    private static DbContextOptions<ApplicationDbContext> OptionsForNewDatabase() =>
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"eventticket-tests-{Guid.NewGuid()}")
            .Options;

    private static ApplicationDbContext Arrange(EventStatus eventStatus, TicketStatus ticketStatus)
    {
        var options = OptionsForNewDatabase();
        Seed(options, eventStatus, ticketStatus);
        var context = new ApplicationDbContext(options);
        context.ChangeTracker.Clear();
        return context;
    }

    private static void Seed(
        DbContextOptions<ApplicationDbContext> options,
        EventStatus eventStatus,
        TicketStatus ticketStatus)
    {
        using var context = new ApplicationDbContext(options);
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
                CreatedDate = now
            },
            new User
            {
                Id = StaffId,
                Name = "Sam Staff",
                Email = "staff@eventticket.local",
                PasswordHash = "hash",
                Role = UserRole.Staff,
                CreatedDate = now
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
            City = "İstanbul",
            Capacity = 250
        });

        context.Categories.Add(new Category { Id = categoryId, Name = "Software" });

        context.Events.Add(new Event
        {
            Id = EventId,
            OrganizerId = OrganizerId,
            VenueId = venueId,
            CategoryId = categoryId,
            Title = "Angular and .NET Meetup",
            CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
            PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
            Capacity = 100,
            Status = eventStatus,
            StartDate = now.AddHours(1),
            EndDate = now.AddHours(5),
            RegistrationStartDate = now.AddDays(-30),
            RegistrationEndDate = now.AddDays(-1),
            CreatedDate = now.AddDays(-40)
        });

        context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = ParticipantId,
            TicketNumber = TicketNumber,
            QrToken = QrToken,
            Status = ticketStatus,
            CreatedDate = now.AddDays(-20)
        });

        context.SaveChanges();
    }

    private sealed class SaveChangesThrowsContext(
        DbContextOptions<ApplicationDbContext> options,
        Exception toThrow) : ApplicationDbContext(options)
    {
        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<int>(toThrow);
    }

    /// <summary>Enough like Npgsql's inner exception for the SqlState reflection check.</summary>
    private sealed class FakePostgresUniqueViolation : Exception
    {
        public string SqlState { get; } = "23505";
    }
}
