using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Venues.Commands.UpdateVenue;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Venues;

/// <summary>
/// Editing a venue is mostly uninteresting. The one thing that can break is the capacity:
/// an event standing in the venue was sized against the number being changed.
/// </summary>
public class UpdateVenueCommandHandlerTests
{
    private static readonly Guid VenueId = Guid.CreateVersion7();
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid CategoryId = Guid.CreateVersion7();

    [Fact]
    public async Task Saves_the_edit_when_the_new_capacity_still_holds_the_event()
    {
        await using var context = Arrange(venueCapacity: 250, eventCapacity: 100);
        var handler = new UpdateVenueCommandHandler(context);

        var result = await handler.Handle(
            new UpdateVenueCommand(VenueId, "Main Hall", "Teknopark Istanbul", "Istanbul", 200),
            CancellationToken.None);

        Assert.Equal("Main Hall", result.Name);
        Assert.Equal(200, result.Capacity);
        Assert.Equal(200, Assert.Single(context.Venues).Capacity);
    }

    [Fact]
    public async Task Allows_a_shrink_down_to_exactly_the_event_that_is_standing_there()
    {
        await using var context = Arrange(venueCapacity: 250, eventCapacity: 100);
        var handler = new UpdateVenueCommandHandler(context);

        var result = await handler.Handle(
            new UpdateVenueCommand(VenueId, "Main Hall", "Teknopark Istanbul", "Istanbul", 100),
            CancellationToken.None);

        Assert.Equal(100, result.Capacity);
    }

    [Fact]
    public async Task Refuses_a_shrink_that_would_strand_an_event()
    {
        await using var context = Arrange(venueCapacity: 250, eventCapacity: 100);
        var handler = new UpdateVenueCommandHandler(context);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new UpdateVenueCommand(VenueId, "Main Hall", "Teknopark Istanbul", "Istanbul", 99),
            CancellationToken.None));

        // Nothing was written: the venue keeps the capacity the event relies on.
        Assert.Equal(250, Assert.Single(context.Venues).Capacity);
    }

    [Fact]
    public async Task A_cancelled_event_does_not_pin_the_capacity()
    {
        // The event was called off, so nobody is standing in the room any more.
        await using var context = Arrange(
            venueCapacity: 250, eventCapacity: 100, eventStatus: EventStatus.Cancelled);

        var handler = new UpdateVenueCommandHandler(context);

        var result = await handler.Handle(
            new UpdateVenueCommand(VenueId, "Main Hall", "Teknopark Istanbul", "Istanbul", 20),
            CancellationToken.None);

        Assert.Equal(20, result.Capacity);
    }

    [Fact]
    public async Task An_empty_venue_can_be_resized_freely()
    {
        await using var context = Arrange(venueCapacity: 250, eventCapacity: null);
        var handler = new UpdateVenueCommandHandler(context);

        var result = await handler.Handle(
            new UpdateVenueCommand(VenueId, "Main Hall", "Teknopark Istanbul", "Istanbul", 1),
            CancellationToken.None);

        Assert.Equal(1, result.Capacity);
    }

    [Fact]
    public async Task Stores_the_name_and_address_trimmed()
    {
        await using var context = Arrange(venueCapacity: 250, eventCapacity: null);
        var handler = new UpdateVenueCommandHandler(context);

        var result = await handler.Handle(
            new UpdateVenueCommand(VenueId, "  Main Hall  ", "  Pendik  ", "Istanbul", 250),
            CancellationToken.None);

        Assert.Equal("Main Hall", result.Name);
        Assert.Equal("Pendik", result.Address);
    }

    [Fact]
    public async Task Reports_an_unknown_venue_as_not_found()
    {
        await using var context = Arrange(venueCapacity: 250, eventCapacity: null);
        var handler = new UpdateVenueCommandHandler(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new UpdateVenueCommand(Guid.CreateVersion7(), "Elsewhere", "Nowhere", "Nowhere City", 10),
            CancellationToken.None));
    }

    // -----------------------------------------------------------------------------------

    /// <summary>
    /// One venue, and - when an event capacity is given - one event standing in it. Only
    /// the numbers and the event status differ between tests.
    /// </summary>
    private static ApplicationDbContext Arrange(
        int venueCapacity,
        int? eventCapacity,
        EventStatus eventStatus = EventStatus.Published)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        context.Venues.Add(new Venue
        {
            Id = VenueId,
            Name = "Main Auditorium",
            Address = "Teknopark Istanbul",
            City = "İstanbul",
            Capacity = venueCapacity
        });

        context.Categories.Add(new Category { Id = CategoryId, Name = "Software" });

        if (eventCapacity is { } capacity)
        {
            context.Events.Add(new Event
            {
                OrganizerId = OrganizerId,
                VenueId = VenueId,
                CategoryId = CategoryId,
                Title = "Angular and .NET Meetup",
                CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
                PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
                Capacity = capacity,
                Status = eventStatus,
                StartDate = now.AddDays(10),
                EndDate = now.AddDays(10).AddHours(4),
                RegistrationStartDate = now,
                RegistrationEndDate = now.AddDays(9),
                CreatedDate = now
            });
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
