using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Favourites.Commands.RemoveFavourite;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Favourites;

public class RemoveFavouriteCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OtherUserId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Removes_the_callers_own_favourite()
    {
        await using var context = Arrange();
        context.Favourites.Add(new Favourite { EventId = EventId, UserId = ParticipantId, CreatedDate = FakeClock.DefaultNow });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = await handler.Handle(new RemoveFavouriteCommand(EventId), CancellationToken.None);

        Assert.Empty(context.Favourites);

        // The whole (now-empty) list comes back, not just an acknowledgement.
        Assert.Empty(result);
    }

    [Fact]
    public async Task Does_not_remove_somebody_elses_favourite()
    {
        await using var context = Arrange();
        context.Favourites.Add(new Favourite { EventId = EventId, UserId = OtherUserId, CreatedDate = FakeClock.DefaultNow });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new RemoveFavouriteCommand(EventId), CancellationToken.None));

        Assert.Single(context.Favourites);
    }

    [Fact]
    public async Task Reports_no_favourite_as_not_found()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new RemoveFavouriteCommand(EventId), CancellationToken.None));
    }

    // -----------------------------------------------------------------------------------

    private static RemoveFavouriteCommandHandler HandlerFor(ApplicationDbContext context) =>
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
            new User { Id = OtherUserId, Name = "Owen Other", Email = "owen@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now });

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
            Capacity = 100,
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
