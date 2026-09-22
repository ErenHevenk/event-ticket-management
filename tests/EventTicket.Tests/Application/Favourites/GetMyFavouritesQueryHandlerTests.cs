using EventTicket.Application.Features.Favourites.Queries.GetMyFavourites;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Favourites;

public class GetMyFavouritesQueryHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OtherUserId = Guid.CreateVersion7();
    private static readonly Guid OlderEventId = Guid.CreateVersion7();
    private static readonly Guid NewerEventId = Guid.CreateVersion7();

    [Fact]
    public async Task Lists_only_the_callers_own_favourites_newest_first()
    {
        await using var context = Arrange();
        var now = FakeClock.DefaultNow;

        context.Favourites.AddRange(
            new Favourite { EventId = OlderEventId, UserId = ParticipantId, CreatedDate = now.AddDays(-2) },
            new Favourite { EventId = NewerEventId, UserId = ParticipantId, CreatedDate = now.AddDays(-1) },
            new Favourite { EventId = OlderEventId, UserId = OtherUserId, CreatedDate = now });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetMyFavouritesQueryHandler(context, new FakeCurrentUser(ParticipantId, UserRole.Participant));

        var favourites = await handler.Handle(new GetMyFavouritesQuery(), CancellationToken.None);

        Assert.Equal(2, favourites.Count);
        Assert.Equal(NewerEventId, favourites.First().EventId);
        Assert.Equal(OlderEventId, favourites.Last().EventId);
    }

    [Fact]
    public async Task Carries_the_events_own_shape_so_the_screen_needs_no_second_request()
    {
        await using var context = Arrange();
        context.Favourites.Add(new Favourite
        {
            EventId = OlderEventId, UserId = ParticipantId, CreatedDate = FakeClock.DefaultNow,
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetMyFavouritesQueryHandler(context, new FakeCurrentUser(ParticipantId, UserRole.Participant));

        var favourite = Assert.Single(await handler.Handle(new GetMyFavouritesQuery(), CancellationToken.None));

        Assert.Equal("Angular and .NET Meetup", favourite.EventTitle);
        Assert.Equal("Software", favourite.CategoryName);
        Assert.Equal("Main Auditorium", favourite.VenueName);
        Assert.Equal(25m, favourite.Price);
        Assert.Equal(EventStatus.Published, favourite.Status);

        // A favourite is a card, so the photograph on it is the cover, not the poster
        // (ADR-0212). The two seeded URLs differ, so reading the wrong column shows up here
        // rather than passing on an equal value.
        Assert.Equal("https://cdn.example.com/events/cover.jpg", favourite.ImageUrl);
        Assert.NotEqual("https://cdn.example.com/events/poster.jpg", favourite.ImageUrl);
    }

    [Fact]
    public async Task Does_not_list_a_favourite_whose_event_was_cancelled()
    {
        await using var context = Arrange();
        var now = FakeClock.DefaultNow;
        var sample = context.Events.First();
        var cancelledId = Guid.CreateVersion7();

        context.Events.Add(new Event
        {
            Id = cancelledId,
            OrganizerId = sample.OrganizerId,
            VenueId = sample.VenueId,
            CategoryId = sample.CategoryId,
            Title = "Called Off",
            CoverImageUrl = sample.CoverImageUrl,
            PosterImageUrl = sample.PosterImageUrl,
            Capacity = sample.Capacity,
            Status = EventStatus.Cancelled,
            StartDate = sample.StartDate,
            EndDate = sample.EndDate,
            RegistrationStartDate = sample.RegistrationStartDate,
            RegistrationEndDate = sample.RegistrationEndDate,
            CreatedDate = now,
        });
        context.Favourites.Add(new Favourite
        {
            EventId = cancelledId,
            UserId = ParticipantId,
            CreatedDate = now,
        });
        await context.SaveChangesAsync();

        var handler = new GetMyFavouritesQueryHandler(context, new FakeCurrentUser(ParticipantId, UserRole.Participant));

        var favourites = await handler.Handle(new GetMyFavouritesQuery(), CancellationToken.None);

        Assert.Empty(favourites);
    }

    [Fact]
    public async Task Answers_an_empty_list_rather_than_null_for_nobody_favourited_anything()
    {
        await using var context = Arrange();
        var handler = new GetMyFavouritesQueryHandler(context, new FakeCurrentUser(ParticipantId, UserRole.Participant));

        var favourites = await handler.Handle(new GetMyFavouritesQuery(), CancellationToken.None);

        Assert.Empty(favourites);
    }

    // -----------------------------------------------------------------------------------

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

        context.Events.AddRange(
            new Event
            {
                Id = OlderEventId,
                OrganizerId = organizerId,
                VenueId = venueId,
                CategoryId = categoryId,
                Title = "Angular and .NET Meetup",
                CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
                PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
                Capacity = 100,
                Price = 25m,
                Status = EventStatus.Published,
                StartDate = now.AddDays(10),
                EndDate = now.AddDays(10).AddHours(4),
                RegistrationStartDate = now.AddDays(-10),
                RegistrationEndDate = now.AddDays(5),
                CreatedDate = now.AddDays(-20)
            },
            new Event
            {
                Id = NewerEventId,
                OrganizerId = organizerId,
                VenueId = venueId,
                CategoryId = categoryId,
                Title = "A Newer Event",
                CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
                PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
                Capacity = 100,
                Status = EventStatus.Published,
                StartDate = now.AddDays(20),
                EndDate = now.AddDays(20).AddHours(4),
                RegistrationStartDate = now.AddDays(-10),
                RegistrationEndDate = now.AddDays(15),
                CreatedDate = now.AddDays(-5)
            });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
