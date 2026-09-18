using EventTicket.Application.Features.Events.Queries.GetTrendingEvents;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Events.GetTrendingEvents;

public class GetTrendingEventsQueryHandlerTests
{
    private static readonly Guid CallerId = Guid.CreateVersion7();
    private static readonly Guid OtherUserId = Guid.CreateVersion7();
    private static readonly Guid AnotherUserId = Guid.CreateVersion7();
    private static readonly Guid MostFavouritedEventId = Guid.CreateVersion7();
    private static readonly Guid LeastFavouritedEventId = Guid.CreateVersion7();
    private static readonly Guid DraftEventId = Guid.CreateVersion7();
    private static readonly Guid CancelledEventId = Guid.CreateVersion7();
    private static readonly Guid CallersOwnFavouriteEventId = Guid.CreateVersion7();

    [Fact]
    public async Task Orders_by_favourite_count_most_first()
    {
        await using var context = Arrange();
        context.Favourites.AddRange(
            Favourite(MostFavouritedEventId, callerId: OtherUserId),
            Favourite(MostFavouritedEventId, callerId: AnotherUserId),
            Favourite(LeastFavouritedEventId, callerId: OtherUserId));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetTrendingEventsQueryHandler(context, new FakeCurrentUser(CallerId, UserRole.Participant));

        var trending = await handler.Handle(new GetTrendingEventsQuery(), CancellationToken.None);

        Assert.Equal(2, trending.Count);
        Assert.Equal(MostFavouritedEventId, trending[0].Id);
        Assert.Equal(2, trending[0].FavouriteCount);
        Assert.Equal(LeastFavouritedEventId, trending[1].Id);
        Assert.Equal(1, trending[1].FavouriteCount);
    }

    [Fact]
    public async Task Excludes_the_callers_own_favourites()
    {
        // The point of this list is what OTHER people like - a caller's own favourites screen
        // already shows them this event, so repeating it here would just be a mirror.
        await using var context = Arrange();
        context.Favourites.AddRange(
            Favourite(CallersOwnFavouriteEventId, callerId: OtherUserId),
            Favourite(CallersOwnFavouriteEventId, callerId: CallerId));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetTrendingEventsQueryHandler(context, new FakeCurrentUser(CallerId, UserRole.Participant));

        var trending = await handler.Handle(new GetTrendingEventsQuery(), CancellationToken.None);

        Assert.Empty(trending);
    }

    [Fact]
    public async Task An_anonymous_caller_sees_everything_with_nothing_to_exclude()
    {
        await using var context = Arrange();
        context.Favourites.Add(Favourite(CallersOwnFavouriteEventId, callerId: OtherUserId));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetTrendingEventsQueryHandler(context, new FakeCurrentUser(null, null));

        var trending = await handler.Handle(new GetTrendingEventsQuery(), CancellationToken.None);

        Assert.Single(trending);
    }

    [Fact]
    public async Task Excludes_a_draft_and_a_cancelled_event_even_if_favourited()
    {
        // A favourite outlives the event's own status (Favourite's own doc comment), but this
        // list exists to sell tickets - nothing here can be bought, so nothing unpublished
        // belongs in it regardless of how many people favourited it before it changed status.
        await using var context = Arrange();
        context.Favourites.AddRange(
            Favourite(DraftEventId, callerId: OtherUserId),
            Favourite(CancelledEventId, callerId: OtherUserId));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetTrendingEventsQueryHandler(context, new FakeCurrentUser(CallerId, UserRole.Participant));

        var trending = await handler.Handle(new GetTrendingEventsQuery(), CancellationToken.None);

        Assert.Empty(trending);
    }

    [Fact]
    public async Task Respects_take()
    {
        await using var context = Arrange();
        context.Favourites.AddRange(
            Favourite(MostFavouritedEventId, callerId: OtherUserId),
            Favourite(LeastFavouritedEventId, callerId: OtherUserId));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetTrendingEventsQueryHandler(context, new FakeCurrentUser(CallerId, UserRole.Participant));

        var trending = await handler.Handle(new GetTrendingEventsQuery(Take: 1), CancellationToken.None);

        Assert.Single(trending);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task A_non_positive_take_still_returns_at_least_one(int take)
    {
        // Respects_take only ever passes an explicit, already-valid number, so it would stay
        // green even with the Math.Clamp floor removed entirely - this pins the floor itself:
        // a caller (or a bug) asking for zero or fewer still gets the smallest useful answer,
        // one row, rather than an empty list that would hide the row this endpoint exists for.
        await using var context = Arrange();
        context.Favourites.AddRange(
            Favourite(MostFavouritedEventId, callerId: OtherUserId),
            Favourite(LeastFavouritedEventId, callerId: OtherUserId));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetTrendingEventsQueryHandler(context, new FakeCurrentUser(CallerId, UserRole.Participant));

        var trending = await handler.Handle(new GetTrendingEventsQuery(Take: take), CancellationToken.None);

        Assert.Single(trending);
    }

    [Fact]
    public async Task Ties_break_on_event_id_rather_than_being_left_to_the_query_plan()
    {
        await using var context = Arrange();
        context.Favourites.AddRange(
            Favourite(LeastFavouritedEventId, callerId: OtherUserId),
            Favourite(MostFavouritedEventId, callerId: OtherUserId));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetTrendingEventsQueryHandler(context, new FakeCurrentUser(CallerId, UserRole.Participant));

        var trending = await handler.Handle(new GetTrendingEventsQuery(), CancellationToken.None);

        var expectedFirst = MostFavouritedEventId.CompareTo(LeastFavouritedEventId) < 0
            ? MostFavouritedEventId
            : LeastFavouritedEventId;
        Assert.Equal(expectedFirst, trending[0].Id);
    }

    [Fact]
    public async Task Carries_the_events_own_shape_so_a_card_needs_no_second_request()
    {
        await using var context = Arrange();
        context.Favourites.Add(Favourite(MostFavouritedEventId, callerId: OtherUserId));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new GetTrendingEventsQueryHandler(context, new FakeCurrentUser(CallerId, UserRole.Participant));

        var trending = Assert.Single(await handler.Handle(new GetTrendingEventsQuery(), CancellationToken.None));

        Assert.Equal("Most Favourited Event", trending.Title);
        Assert.Equal("Software", trending.CategoryName);
        Assert.Equal("Main Auditorium", trending.VenueName);
        Assert.Equal("İstanbul", trending.VenueCity);
        Assert.Equal(25m, trending.Price);
        Assert.Equal("https://cdn.example.com/events/cover.jpg", trending.CoverImageUrl);
    }

    // -----------------------------------------------------------------------------------

    private static Favourite Favourite(Guid eventId, Guid callerId) => new()
    {
        EventId = eventId, UserId = callerId, CreatedDate = FakeClock.DefaultNow,
    };

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User { Id = CallerId, Name = "The Caller", Email = "caller@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
            new User { Id = OtherUserId, Name = "Owen Other", Email = "owen@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
            new User { Id = AnotherUserId, Name = "Ada Another", Email = "ada@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now });

        context.Venues.Add(new Venue { Id = venueId, Name = "Main Auditorium", Address = "Somewhere", City = "İstanbul", Capacity = 500 });
        context.Categories.Add(new Category { Id = categoryId, Name = "Software" });

        Event EventOf(Guid id, string title, EventStatus status) => new()
        {
            Id = id,
            OrganizerId = organizerId,
            VenueId = venueId,
            CategoryId = categoryId,
            Title = title,
            CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
            PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
            Capacity = 100,
            Price = 25m,
            Status = status,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(10).AddHours(4),
            RegistrationStartDate = now.AddDays(-10),
            RegistrationEndDate = now.AddDays(5),
            CreatedDate = now.AddDays(-20),
        };

        context.Events.AddRange(
            EventOf(MostFavouritedEventId, "Most Favourited Event", EventStatus.Published),
            EventOf(LeastFavouritedEventId, "Least Favourited Event", EventStatus.Published),
            EventOf(CallersOwnFavouriteEventId, "The Caller's Own Favourite", EventStatus.Published),
            EventOf(DraftEventId, "Still a Draft", EventStatus.Draft),
            EventOf(CancelledEventId, "Called Off", EventStatus.Cancelled));

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
