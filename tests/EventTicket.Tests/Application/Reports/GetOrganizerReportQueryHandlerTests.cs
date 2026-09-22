using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.Reports.Queries.GetOrganizerReport;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;
using FeedbackEntity = EventTicket.Domain.Entities.Feedback;

namespace EventTicket.Tests.Application.Reports;

public class GetOrganizerReportQueryHandlerTests
{
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid OtherOrganizerId = Guid.CreateVersion7();
    private static readonly Guid AdminId = Guid.CreateVersion7();
    private static readonly Guid VenueId = Guid.CreateVersion7();
    private static readonly Guid CategoryId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = FakeClock.DefaultNow;

    [Fact]
    public async Task Reports_all_zero_for_an_organizer_with_no_events()
    {
        await using var context = Arrange();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(0, result.TotalEvents);
        Assert.Equal(0, result.TotalTicketsIssued);
        Assert.Equal(0, result.TotalCheckedIn);
        Assert.Equal(0, result.TotalCapacity);
        Assert.Equal(0d, result.OverallOccupancyRatePercentage);
        Assert.Null(result.AverageRating);
        Assert.Equal(0, result.TotalFeedbackCount);
        Assert.Equal(0.00m, result.TotalGrossRevenue);
        Assert.Empty(result.Categories);
        Assert.Empty(result.Events);
    }

    [Fact]
    public async Task Aggregates_tickets_across_multiple_events()
    {
        await using var context = Arrange();
        var eventA = AddEvent(context, EventStatus.Completed, capacity: 10);
        var eventB = AddEvent(context, EventStatus.Published, capacity: 5);

        AddTicket(context, eventA, TicketStatus.CheckedIn);
        AddTicket(context, eventA, TicketStatus.CheckedIn);
        AddTicket(context, eventA, TicketStatus.Cancelled);
        AddTicket(context, eventB, TicketStatus.Active);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(2, result.TotalEvents);
        // Cancelled does not occupy a seat, so issued = 2 (checked-in) + 1 (active) = 3.
        Assert.Equal(3, result.TotalTicketsIssued);
        Assert.Equal(2, result.TotalCheckedIn);

        var rowA = Assert.Single(result.Events, row => row.EventId == eventA);
        Assert.Equal(2, rowA.TicketsIssued);
        Assert.Equal(2, rowA.CheckedInCount);
        Assert.Equal(20d, rowA.OccupancyRatePercentage); // 2 checked-in / 10 capacity

        var rowB = Assert.Single(result.Events, row => row.EventId == eventB);
        Assert.Equal(1, rowB.TicketsIssued);
        Assert.Equal(0, rowB.CheckedInCount);
        Assert.Equal(0d, rowB.OccupancyRatePercentage); // nobody checked in yet
    }

    [Fact]
    public async Task Excludes_a_draft_event_from_the_occupancy_average_but_still_lists_it()
    {
        await using var context = Arrange();
        var published = AddEvent(context, EventStatus.Completed, capacity: 10);
        var draft = AddEvent(context, EventStatus.Draft, capacity: 50);

        AddTicket(context, published, TicketStatus.CheckedIn);
        AddTicket(context, published, TicketStatus.CheckedIn);
        // A Draft can never have tickets in practice, but even a stray row must not count.
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(2, result.TotalEvents);
        // Only the Published event's own 20% counts - not blended with the Draft's own rate.
        Assert.Equal(20d, result.OverallOccupancyRatePercentage);
        // The Draft's 50 seats are out of the denominator too, not just out of the average.
        Assert.Equal(10, result.TotalCapacity);
        Assert.Contains(result.Events, row => row.EventId == draft);
    }

    [Fact]
    public async Task A_cancelled_event_is_listed_with_its_revenue_but_excluded_from_overall_occupancy()
    {
        await using var context = Arrange();
        var live = AddEvent(context, EventStatus.Completed, capacity: 10);
        var cancelled = AddEvent(context, EventStatus.Cancelled, capacity: 50);

        AddTicket(context, live, TicketStatus.CheckedIn);
        AddTicket(context, cancelled, TicketStatus.Active);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var paid = new Dictionary<Guid, decimal>
        {
            [live] = 100.00m,
            [cancelled] = 250.00m,
        };
        var result = await Handler(context, OrganizerId, UserRole.Organizer, new StubRevenue(paid))
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(2, result.TotalEvents);
        Assert.Contains(result.Events, row => row.EventId == cancelled);
        Assert.Equal(350.00m, result.TotalGrossRevenue);
        Assert.Equal(250.00m, Assert.Single(result.Events, row => row.EventId == cancelled).GrossRevenue);
        // Cancelled is off the catalogue, not off the books - its seats still must not count
        // toward the organizer-wide occupancy denominator, the same way Draft's do not.
        Assert.Equal(10, result.TotalCapacity);
    }

    [Fact]
    public async Task Weights_the_overall_occupancy_by_seat_count_not_by_event()
    {
        await using var context = Arrange();
        var conference = AddEvent(context, EventStatus.Completed, capacity: 500);
        var workshop = AddEvent(context, EventStatus.Completed, capacity: 10);

        for (var i = 0; i < 250; i++)
        {
            AddTicket(context, conference, TicketStatus.CheckedIn);
        }
        AddTicket(context, workshop, TicketStatus.CheckedIn);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        // Mean of the two rows' own rates would be (50.0 + 10.0) / 2 = 30.0. Counted properly -
        // 251 admissions against 510 seats - it is 49.2: the ten-seat room does not get an
        // equal vote against the five-hundred-seat one.
        Assert.Equal(49.2d, result.OverallOccupancyRatePercentage);
        // TotalCapacity is the same 510 the percentage was computed from, so a caller can
        // reproduce it from TotalCheckedIn and TotalCapacity rather than take it on faith.
        Assert.Equal(510, result.TotalCapacity);
        Assert.Equal(
            result.OverallOccupancyRatePercentage,
            Math.Round(100d * result.TotalCheckedIn / result.TotalCapacity, 1, MidpointRounding.AwayFromZero));
    }

    [Fact]
    public async Task Leaves_the_overall_rating_null_when_none_of_the_organizers_events_have_feedback()
    {
        await using var context = Arrange();
        var quiet = AddEvent(context, EventStatus.Completed, capacity: 10);
        AddTicket(context, quiet, TicketStatus.CheckedIn);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Null(result.AverageRating);
    }

    [Fact]
    public async Task Weights_the_overall_rating_by_review_count_not_by_event()
    {
        await using var context = Arrange();
        var popular = AddEvent(context, EventStatus.Completed, capacity: 10);
        var quiet = AddEvent(context, EventStatus.Completed, capacity: 10);

        AddFeedback(context, popular, rating: 1);
        AddFeedback(context, popular, rating: 1);
        AddFeedback(context, popular, rating: 1);
        AddFeedback(context, quiet, rating: 5);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        // Mean-of-means would be (1 + 5) / 2 = 3. Weighted: (1+1+1+5) / 4 = 2.
        Assert.Equal(2d, result.AverageRating);
        Assert.Equal(4, result.TotalFeedbackCount);
    }

    [Fact]
    public async Task Leaves_the_average_rating_null_for_an_event_with_no_reviews()
    {
        await using var context = Arrange();
        var quiet = AddEvent(context, EventStatus.Completed, capacity: 10);
        AddTicket(context, quiet, TicketStatus.CheckedIn);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        var row = Assert.Single(result.Events);
        Assert.Null(row.AverageRating);
        Assert.Equal(0, row.FeedbackCount);
    }

    [Fact]
    public async Task Only_shows_the_callers_own_events_to_an_organizer()
    {
        await using var context = Arrange();
        AddEvent(context, EventStatus.Published, capacity: 10);
        AddEvent(context, EventStatus.Published, capacity: 10, organizerId: OtherOrganizerId);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(1, result.TotalEvents);
    }

    [Fact]
    public async Task Lets_an_admin_see_every_organizers_events()
    {
        await using var context = Arrange();
        AddEvent(context, EventStatus.Published, capacity: 10);
        AddEvent(context, EventStatus.Published, capacity: 10, organizerId: OtherOrganizerId);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, AdminId, UserRole.Admin)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(2, result.TotalEvents);
    }

    [Fact]
    public async Task Gross_is_zero_until_the_paid_column_exists()
    {
        await using var context = Arrange();
        var eventA = AddEvent(context, EventStatus.Completed, capacity: 10);
        AddTicket(context, eventA, TicketStatus.CheckedIn);
        AddTicket(context, eventA, TicketStatus.Active);
        AddTicket(context, eventA, TicketStatus.Cancelled);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Handler(context, OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(0.00m, result.TotalGrossRevenue);
        Assert.Equal(0.00m, Assert.Single(result.Events).GrossRevenue);
        Assert.Equal(0.00m, Assert.Single(result.Categories).GrossRevenue);
        Assert.Equal(2, result.TotalTicketsIssued);
    }

    [Fact]
    public async Task Reads_what_was_paid_from_the_revenue_source_not_from_a_price_times_count()
    {
        await using var context = Arrange();
        var eventA = AddEvent(context, EventStatus.Completed, capacity: 10);
        AddTicket(context, eventA, TicketStatus.CheckedIn);
        AddTicket(context, eventA, TicketStatus.Active);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var paid = new Dictionary<Guid, decimal> { [eventA] = 37.50m };
        var result = await Handler(context, OrganizerId, UserRole.Organizer, new StubRevenue(paid))
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(37.50m, result.TotalGrossRevenue);
        Assert.Equal(37.50m, Assert.Single(result.Events).GrossRevenue);
        Assert.Equal(37.50m, Assert.Single(result.Categories).GrossRevenue);
    }

    [Fact]
    public async Task Rolls_tickets_sold_and_gross_up_by_category()
    {
        await using var context = Arrange();
        var musicId = Guid.CreateVersion7();
        context.Categories.Add(new Category { Id = musicId, Name = "Music", Slug = "concert" });
        await context.SaveChangesAsync();

        var softwareEvent = AddEvent(context, EventStatus.Completed, capacity: 10, title: "Meetup");
        var musicEvent = AddEvent(
            context, EventStatus.Published, capacity: 20, title: "Festival", categoryId: musicId);

        AddTicket(context, softwareEvent, TicketStatus.CheckedIn);
        AddTicket(context, softwareEvent, TicketStatus.CheckedIn);
        AddTicket(context, musicEvent, TicketStatus.Active);
        AddTicket(context, musicEvent, TicketStatus.Cancelled);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var paid = new Dictionary<Guid, decimal>
        {
            [softwareEvent] = 20.00m,
            [musicEvent] = 5.00m
        };
        var result = await Handler(context, OrganizerId, UserRole.Organizer, new StubRevenue(paid))
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(2, result.Categories.Count);

        var music = Assert.Single(result.Categories, row => row.CategoryName == "Music");
        Assert.Equal(1, music.TicketsSold);
        Assert.Equal(5.00m, music.GrossRevenue);
        Assert.Equal("concert", music.CategorySlug);

        var software = Assert.Single(result.Categories, row => row.CategoryName == "Software");
        Assert.Equal(2, software.TicketsSold);
        Assert.Equal(20.00m, software.GrossRevenue);
        Assert.Null(software.CategorySlug);

        Assert.Equal("Music", result.Categories[0].CategoryName);
        Assert.Equal("Software", result.Categories[1].CategoryName);
    }

    // -----------------------------------------------------------------------------------

    private static GetOrganizerReportQueryHandler Handler(
        ApplicationDbContext context, Guid userId, UserRole role, ITicketRevenueSource? revenue = null) =>
        new(context, new FakeCurrentUser(userId, role), revenue ?? new EmptyTicketRevenueSource());

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();

        context.Users.AddRange(
            NewUser(OrganizerId, "Olivia Organizer", "organizer@eventticket.local", UserRole.Organizer),
            NewUser(OtherOrganizerId, "Owen Organizer", "owen@eventticket.local", UserRole.Organizer),
            NewUser(AdminId, "System Admin", "admin@eventticket.local", UserRole.Admin));

        context.Venues.Add(new Venue
        {
            Id = VenueId, Name = "Main Auditorium", Address = "Somewhere", City = "İstanbul", Capacity = 500
        });
        context.Categories.Add(new Category { Id = CategoryId, Name = "Software" });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }

    private static Guid AddEvent(
        ApplicationDbContext context,
        EventStatus status,
        int capacity,
        Guid? organizerId = null,
        Guid? categoryId = null,
        string title = "Angular and .NET Meetup")
    {
        var eventId = Guid.CreateVersion7();

        context.Events.Add(new Event
        {
            Id = eventId,
            OrganizerId = organizerId ?? OrganizerId,
            VenueId = VenueId,
            CategoryId = categoryId ?? CategoryId,
            Title = title,
            CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
            PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
            Capacity = capacity,
            Status = status,
            StartDate = Now.AddDays(10),
            EndDate = Now.AddDays(10).AddHours(4),
            RegistrationStartDate = Now.AddDays(-10),
            RegistrationEndDate = Now.AddDays(5),
            CreatedDate = Now.AddDays(-20)
        });

        return eventId;
    }

    private static void AddTicket(ApplicationDbContext context, Guid eventId, TicketStatus status)
    {
        var number = context.Tickets.Local.Count + 1;

        context.Tickets.Add(new Ticket
        {
            EventId = eventId,
            UserId = OrganizerId, // who bought it doesn't matter for this report
            TicketNumber = $"EVT-2026-{number:D6}",
            QrToken = $"qr-token-{number:D6}",
            Status = status,
            CreatedDate = Now
        });
    }

    private static void AddFeedback(ApplicationDbContext context, Guid eventId, int rating)
    {
        context.Feedbacks.Add(new FeedbackEntity
        {
            EventId = eventId,
            UserId = Guid.CreateVersion7(),
            Rating = rating,
            Comment = null,
            CreatedDate = Now
        });
    }

    private static User NewUser(Guid id, string name, string email, UserRole role) => new()
    {
        Id = id, Name = name, Email = email, PasswordHash = "hash", Role = role, CreatedDate = Now
    };

    private sealed class StubRevenue(IReadOnlyDictionary<Guid, decimal> paid) : ITicketRevenueSource
    {
        public Task<decimal> SumPaidForEventAsync(Guid eventId, CancellationToken cancellationToken) =>
            Task.FromResult(paid.GetValueOrDefault(eventId));

        public Task<IReadOnlyDictionary<Guid, decimal>> SumPaidForEventsAsync(
            IReadOnlyList<Guid> eventIds,
            CancellationToken cancellationToken) =>
            Task.FromResult(paid);
    }
}
