using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Tickets;
using EventTicket.Application.Features.Waitlist;
using EventTicket.Application.Features.Waitlist.Commands.JoinWaitlist;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Waitlist;

public class JoinWaitlistCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Joins_the_waitlist_when_the_event_is_full()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var handler = HandlerFor(context);

        var result = await handler.Handle(new JoinWaitlistCommand(EventId), CancellationToken.None);

        Assert.Equal(EventId, result.EventId);
        Assert.Equal(1, result.Position);
        Assert.Single(context.WaitlistEntries);
    }

    [Fact]
    public async Task Refuses_to_join_when_seats_are_still_open()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 10, existingActiveTickets: 0);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new JoinWaitlistCommand(EventId), CancellationToken.None));

        Assert.Empty(context.WaitlistEntries);
    }

    [Fact]
    public async Task Refuses_a_duplicate_join()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = ParticipantId, CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new JoinWaitlistCommand(EventId), CancellationToken.None));

        // The sequential half of #191's follow-up: this refusal used to carry no errorCode at
        // all. The concurrent loser of the same race gets the same message and code from
        // WaitlistPersistenceConflicts - see tools/race-waitlist-join.py for that half, which
        // the in-memory provider here cannot produce.
        Assert.Equal("You are already on the waitlist for this event.", exception.Message);
        Assert.Equal(WaitlistErrorCodes.AlreadyWaiting, exception.ErrorCode);
        Assert.Single(context.WaitlistEntries);
    }

    [Fact]
    public async Task Refuses_someone_who_already_holds_a_ticket()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 0);
        context.Tickets.Add(new Ticket
        {
            EventId = EventId, UserId = ParticipantId, TicketNumber = "EVT-2026-000001",
            QrToken = "already-holds-one", Status = TicketStatus.Active, CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new JoinWaitlistCommand(EventId), CancellationToken.None));

        Assert.Empty(context.WaitlistEntries);
    }

    [Fact]
    public async Task Position_accounts_for_whoever_joined_earlier()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        context.WaitlistEntries.AddRange(
            new WaitlistEntry
            {
                EventId = EventId, UserId = Guid.CreateVersion7(),
                CreatedDate = FakeClock.DefaultNow.AddMinutes(-10)
            },
            new WaitlistEntry
            {
                EventId = EventId, UserId = Guid.CreateVersion7(),
                CreatedDate = FakeClock.DefaultNow.AddMinutes(-5)
            });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = await handler.Handle(new JoinWaitlistCommand(EventId), CancellationToken.None);

        Assert.Equal(3, result.Position);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new JoinWaitlistCommand(Guid.CreateVersion7()), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_to_join_the_waitlist_for_a_priced_event()
    {
        await using var context = Arrange(EventStatus.Published, capacity: 1, existingActiveTickets: 1, price: 250m);
        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new JoinWaitlistCommand(EventId), CancellationToken.None));

        Assert.Equal("This event is not free. Buy a ticket from checkout.", exception.Message);
        Assert.Equal(TicketErrorCodes.EventNotFree, exception.ErrorCode);
        Assert.Empty(context.WaitlistEntries);
    }

    [Fact]
    public async Task Refuses_to_join_once_the_registration_window_has_closed()
    {
        await using var context = Arrange(
            EventStatus.Published, capacity: 1, existingActiveTickets: 1,
            registrationEndDate: FakeClock.DefaultNow.AddDays(-1));
        var handler = HandlerFor(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new JoinWaitlistCommand(EventId), CancellationToken.None));

        // #191: this used to carry neither a code nor an eventId, the one inconsistency #188
        // left behind - the same refusal from registration and checkout has carried both since.
        Assert.Equal("Registration is not open for this event.", exception.Message);
        Assert.Equal(TicketErrorCodes.RegistrationNotOpen, exception.ErrorCode);
        Assert.Equal(EventId, exception.Extensions["eventId"]);
    }

    // -----------------------------------------------------------------------------------

    private static JoinWaitlistCommandHandler HandlerFor(ApplicationDbContext context) =>
        new(context, new FakeCurrentUser(ParticipantId, UserRole.Participant), new FakeClock());

    private static ApplicationDbContext Arrange(
        EventStatus eventStatus,
        int capacity,
        int existingActiveTickets,
        DateTimeOffset? registrationEndDate = null,
        decimal price = 0m)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User { Id = ParticipantId, Name = "Pat Participant", Email = "participant@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
            new User { Id = organizerId, Name = "Olivia Organizer", Email = "organizer@eventticket.local", PasswordHash = "hash", Role = UserRole.Organizer, CreatedDate = now });

        context.Venues.Add(new Venue { Id = venueId, Name = "Main Auditorium", Address = "Somewhere", City = "İstanbul", Capacity = 500 });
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
            Capacity = capacity,
            Price = price,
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
        context.ChangeTracker.Clear();

        return context;
    }
}
