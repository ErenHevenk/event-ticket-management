using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardRevenue;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.CheckIn;

public class GetEventDashboardRevenueQueryHandlerTests
{
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid OtherOrganizerId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Counts_seats_held_and_reads_zero_until_the_paid_column_exists()
    {
        await using var context = Arrange(active: 2, checkedIn: 1, cancelled: 4);
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, new EmptyTicketRevenueSource());

        var result = await handler.Handle(
            new GetEventDashboardRevenueQuery(EventId), CancellationToken.None);

        Assert.Equal(EventId, result.EventId);
        Assert.Equal(3, result.TicketsSold);
        Assert.Equal(0.00m, result.GrossRevenue);
    }

    [Fact]
    public async Task A_cancelled_ticket_is_not_sold_and_is_not_revenue()
    {
        await using var context = Arrange(active: 0, checkedIn: 0, cancelled: 5);
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, new EmptyTicketRevenueSource());

        var result = await handler.Handle(
            new GetEventDashboardRevenueQuery(EventId), CancellationToken.None);

        Assert.Equal(0, result.TicketsSold);
        Assert.Equal(0.00m, result.GrossRevenue);
    }

    [Fact]
    public async Task Reads_what_was_paid_from_the_source_not_from_a_price_times_count()
    {
        await using var context = Arrange(active: 2, checkedIn: 0, cancelled: 0);
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, new StubRevenue(40.00m));

        var result = await handler.Handle(
            new GetEventDashboardRevenueQuery(EventId), CancellationToken.None);

        Assert.Equal(2, result.TicketsSold);
        Assert.Equal(40.00m, result.GrossRevenue);
    }

    [Fact]
    public async Task Refuses_another_organizer()
    {
        await using var context = Arrange(active: 1, checkedIn: 0, cancelled: 0);
        var handler = HandlerFor(context, OtherOrganizerId, UserRole.Organizer, new EmptyTicketRevenueSource());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new GetEventDashboardRevenueQuery(EventId), CancellationToken.None));
    }

    [Fact]
    public async Task An_admin_may_read_any_event()
    {
        await using var context = Arrange(active: 1, checkedIn: 0, cancelled: 0);
        var handler = HandlerFor(context, Guid.CreateVersion7(), UserRole.Admin, new EmptyTicketRevenueSource());

        var result = await handler.Handle(
            new GetEventDashboardRevenueQuery(EventId), CancellationToken.None);

        Assert.Equal(EventId, result.EventId);
        Assert.Equal(1, result.TicketsSold);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = Arrange(active: 0, checkedIn: 0, cancelled: 0);
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, new EmptyTicketRevenueSource());

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetEventDashboardRevenueQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    [Fact]
    public async Task A_cancelled_event_is_not_found()
    {
        await using var context = Arrange(active: 0, checkedIn: 0, cancelled: 0);
        var calledOff = context.Events.Single(e => e.Id == EventId);
        calledOff.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();

        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer, new EmptyTicketRevenueSource());

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetEventDashboardRevenueQuery(EventId), CancellationToken.None));
    }

    private static GetEventDashboardRevenueQueryHandler HandlerFor(
        ApplicationDbContext context,
        Guid userId,
        UserRole role,
        ITicketRevenueSource source) =>
        new(context, new FakeCurrentUser(userId, role), source);

    private static ApplicationDbContext Arrange(int active, int checkedIn, int cancelled)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();
        var participantId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = OrganizerId,
            Name = "Olivia Organizer",
            Email = "organizer@eventticket.local",
            PasswordHash = "hash",
            Role = UserRole.Organizer,
            CreatedDate = now
        });
        context.Users.Add(new User
        {
            Id = OtherOrganizerId,
            Name = "Other Organizer",
            Email = "other@eventticket.local",
            PasswordHash = "hash",
            Role = UserRole.Organizer,
            CreatedDate = now
        });
        context.Users.Add(new User
        {
            Id = participantId,
            Name = "Pat Participant",
            Email = "pat@eventticket.local",
            PasswordHash = "hash",
            Role = UserRole.Participant,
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
            Status = EventStatus.Published,
            StartDate = now.AddHours(1),
            EndDate = now.AddHours(5),
            RegistrationStartDate = now.AddDays(-30),
            RegistrationEndDate = now.AddDays(-1),
            CreatedDate = now.AddDays(-40)
        });

        var n = 0;
        void Add(TicketStatus status, int count)
        {
            for (var i = 0; i < count; i++)
            {
                n++;
                context.Tickets.Add(new Ticket
                {
                    EventId = EventId,
                    UserId = participantId,
                    TicketNumber = $"EVT-2026-{n:D6}",
                    QrToken = $"qr-token-{n:D6}",
                    Status = status,
                    CreatedDate = now
                });
            }
        }

        Add(TicketStatus.Active, active);
        Add(TicketStatus.CheckedIn, checkedIn);
        Add(TicketStatus.Cancelled, cancelled);

        context.SaveChanges();
        context.ChangeTracker.Clear();
        return context;
    }

    private sealed class StubRevenue(decimal gross) : ITicketRevenueSource
    {
        public Task<decimal> SumPaidForEventAsync(Guid eventId, CancellationToken cancellationToken) =>
            Task.FromResult(gross);

        public Task<IReadOnlyDictionary<Guid, decimal>> SumPaidForEventsAsync(
            IReadOnlyList<Guid> eventIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, decimal>>(
                eventIds.ToDictionary(id => id, _ => gross));
    }
}
