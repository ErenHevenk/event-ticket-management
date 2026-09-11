using EventTicket.Application.Features.Waitlist.Queries.GetMyWaitlistEntries;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Waitlist;

public class GetMyWaitlistEntriesQueryHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OtherUserId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Returns_the_callers_entries_newest_first()
    {
        var now = FakeClock.DefaultNow;
        await using var context = Arrange();
        context.WaitlistEntries.AddRange(
            new WaitlistEntry { EventId = EventId, UserId = ParticipantId, CreatedDate = now.AddMinutes(-10) },
            new WaitlistEntry { EventId = EventId, UserId = OtherUserId, CreatedDate = now.AddMinutes(-8) });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetMyWaitlistEntriesQuery(), CancellationToken.None);

        var entry = Assert.Single(result);
        Assert.Equal(EventId, entry.EventId);
        Assert.Equal(1, entry.Position);
    }

    [Fact]
    public async Task Does_not_return_another_users_entries()
    {
        await using var context = Arrange();
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = OtherUserId, CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetMyWaitlistEntriesQuery(), CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task Position_counts_only_the_entries_ahead()
    {
        var now = FakeClock.DefaultNow;
        await using var context = Arrange();
        context.WaitlistEntries.AddRange(
            new WaitlistEntry { EventId = EventId, UserId = Guid.CreateVersion7(), CreatedDate = now.AddMinutes(-10) },
            new WaitlistEntry { EventId = EventId, UserId = Guid.CreateVersion7(), CreatedDate = now.AddMinutes(-5) },
            new WaitlistEntry { EventId = EventId, UserId = ParticipantId, CreatedDate = now });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetMyWaitlistEntriesQuery(), CancellationToken.None);

        var entry = Assert.Single(result);
        Assert.Equal(3, entry.Position);
    }

    [Fact]
    public async Task A_cancelled_event_drops_out_of_the_waitlist()
    {
        await using var context = Arrange();
        context.WaitlistEntries.Add(new WaitlistEntry
        {
            EventId = EventId, UserId = ParticipantId, CreatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();

        var @event = context.Events.Single(e => e.Id == EventId);
        @event.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await HandlerFor(context).Handle(new GetMyWaitlistEntriesQuery(), CancellationToken.None);

        Assert.Empty(result);
    }

    // -----------------------------------------------------------------------------------

    private static GetMyWaitlistEntriesQueryHandler HandlerFor(ApplicationDbContext context) =>
        new(context, new FakeCurrentUser(ParticipantId, UserRole.Participant));

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User { Id = ParticipantId, Name = "Pat Participant", Email = "participant@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
            new User { Id = OtherUserId, Name = "Owen Other", Email = "owen@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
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
            Capacity = 1,
            Status = EventStatus.Published,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(10).AddHours(4),
            RegistrationStartDate = now.AddDays(-10),
            RegistrationEndDate = now.AddDays(5),
            CreatedDate = now.AddDays(-20)
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
