using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Favourites.Commands.AddFavourite;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Favourites;

public class AddFavouriteCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();
    private static readonly Guid OtherEventId = Guid.CreateVersion7();

    [Fact]
    public async Task Favourites_the_event_for_the_caller()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        var result = await handler.Handle(new AddFavouriteCommand(EventId), CancellationToken.None);

        var stored = Assert.Single(context.Favourites);
        Assert.Equal(EventId, stored.EventId);
        Assert.Equal(ParticipantId, stored.UserId);
        Assert.Equal(FakeClock.DefaultNow, stored.CreatedDate);

        // The whole list comes back, not just an acknowledgement - the same choice CartReader made.
        var favourited = Assert.Single(result);
        Assert.Equal(EventId, favourited.EventId);
        Assert.Equal("Angular and .NET Meetup", favourited.EventTitle);
    }

    [Fact]
    public async Task Refuses_an_event_that_does_not_exist()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        var missingEventId = Guid.CreateVersion7();

        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new AddFavouriteCommand(missingEventId), CancellationToken.None));

        Assert.Empty(context.Favourites);
    }

    [Fact]
    public async Task Refuses_favouriting_the_same_event_twice()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        await handler.Handle(new AddFavouriteCommand(EventId), CancellationToken.None);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new AddFavouriteCommand(EventId), CancellationToken.None));

        // Not two rows - the second attempt never got as far as adding one, and threw before
        // it could answer with a list at all.
        Assert.Single(context.Favourites);
    }

    [Fact]
    public async Task Capacity_and_window_are_none_of_this_handlers_business()
    {
        // Favouriting is not registering (#106) - a full event, one whose window has closed,
        // both favourite the same way. This event fails both and still favourites cleanly.
        await using var context = Arrange();
        var fullClosedEvent = context.Events.Single(e => e.Id == OtherEventId);
        fullClosedEvent.Capacity = 0;
        fullClosedEvent.RegistrationEndDate = FakeClock.DefaultNow.AddDays(-100);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        var result = await handler.Handle(new AddFavouriteCommand(OtherEventId), CancellationToken.None);

        Assert.Single(context.Favourites, favourite => favourite.EventId == OtherEventId);
        Assert.Single(result, favourite => favourite.EventId == OtherEventId);
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.PendingApproval)]
    public async Task Refuses_an_event_a_participant_cannot_see(EventStatus hiddenStatus)
    {
        // Rule 1: a draft or a submission still awaiting a decision does not exist as far as a
        // participant is concerned - the same 404 GetEventByIdQueryHandler and
        // GetPublicEventsQueryHandler already give it. Answering with the event's own title,
        // venue and dates here (Add answers with the whole list) would be a second way past
        // that rule, on an endpoint Participant-only, so nobody legitimately reaching this
        // handler could ever be the organizer it belongs to.
        await using var context = Arrange();
        var hiddenEvent = context.Events.Single(e => e.Id == OtherEventId);
        hiddenEvent.Status = hiddenStatus;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new AddFavouriteCommand(OtherEventId), CancellationToken.None));

        Assert.Empty(context.Favourites);
    }

    // -----------------------------------------------------------------------------------

    private static AddFavouriteCommandHandler HandlerFor(ApplicationDbContext context) =>
        new(context, new FakeCurrentUser(ParticipantId, UserRole.Participant), new FakeClock());

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = ParticipantId, Name = "Pat Participant", Email = "participant@eventticket.local",
            PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now,
        });

        context.Venues.Add(new Venue { Id = venueId, Name = "Main Auditorium", Address = "Somewhere", City = "İstanbul", Capacity = 500 });
        context.Categories.Add(new Category { Id = categoryId, Name = "Software" });

        context.Events.AddRange(
            new Event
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
            },
            new Event
            {
                Id = OtherEventId,
                OrganizerId = organizerId,
                VenueId = venueId,
                CategoryId = categoryId,
                Title = "A Draft Nobody Can Register For",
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
