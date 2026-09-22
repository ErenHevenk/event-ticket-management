using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.CheckIn.Queries.GetEventDashboardMetrics;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;
using CheckInEntity = EventTicket.Domain.Entities.CheckIn;

namespace EventTicket.Tests.Application.CheckIn;

public class GetEventDashboardMetricsQueryHandlerTests
{
    private static readonly Guid OrganizerId = Guid.CreateVersion7();
    private static readonly Guid OtherOrganizerId = Guid.CreateVersion7();
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid StaffId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Counts_issued_seats_checked_in_and_remaining()
    {
        await using var context = Arrange(activeTickets: 2, checkedInTickets: 3, cancelledTickets: 1);
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer);

        var result = await handler.Handle(
            new GetEventDashboardMetricsQuery(EventId), CancellationToken.None);

        Assert.Equal(EventId, result.EventId);
        Assert.Equal("Angular and .NET Meetup", result.EventTitle);
        Assert.Equal(100, result.TotalCapacity);
        Assert.Equal(5, result.TotalTicketsIssued);
        Assert.Equal(3, result.CheckedInCount);
        Assert.Equal(2, result.RemainingAttendees);
        Assert.Equal(3.0, result.OccupancyRatePercentage);
        Assert.Equal(3, result.RecentCheckIns.Count);
        Assert.Equal("Pat Participant", result.RecentCheckIns[0].ParticipantName);
    }

    [Fact]
    public async Task A_cancelled_ticket_does_not_count_as_issued()
    {
        await using var context = Arrange(activeTickets: 0, checkedInTickets: 0, cancelledTickets: 4);
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer);

        var result = await handler.Handle(
            new GetEventDashboardMetricsQuery(EventId), CancellationToken.None);

        Assert.Equal(0, result.TotalTicketsIssued);
        Assert.Equal(0, result.CheckedInCount);
        Assert.Equal(0, result.RemainingAttendees);
        Assert.Equal(0, result.OccupancyRatePercentage);
        Assert.Empty(result.RecentCheckIns);
    }

    [Fact]
    public async Task Refuses_another_organizer()
    {
        await using var context = Arrange(activeTickets: 1, checkedInTickets: 0, cancelledTickets: 0);
        var handler = HandlerFor(context, OtherOrganizerId, UserRole.Organizer);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new GetEventDashboardMetricsQuery(EventId), CancellationToken.None));
    }

    [Fact]
    public async Task An_admin_may_read_any_dashboard()
    {
        await using var context = Arrange(activeTickets: 1, checkedInTickets: 0, cancelledTickets: 0);
        var handler = HandlerFor(context, Guid.CreateVersion7(), UserRole.Admin);

        var result = await handler.Handle(
            new GetEventDashboardMetricsQuery(EventId), CancellationToken.None);

        Assert.Equal(1, result.TotalTicketsIssued);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = Arrange(activeTickets: 0, checkedInTickets: 0, cancelledTickets: 0);
        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetEventDashboardMetricsQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    [Fact]
    public async Task A_cancelled_event_is_not_found()
    {
        await using var context = Arrange(activeTickets: 0, checkedInTickets: 0, cancelledTickets: 0);
        var calledOff = context.Events.Single(e => e.Id == EventId);
        calledOff.Status = EventStatus.Cancelled;
        await context.SaveChangesAsync();

        var handler = HandlerFor(context, OrganizerId, UserRole.Organizer);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetEventDashboardMetricsQuery(EventId), CancellationToken.None));
    }

    private static GetEventDashboardMetricsQueryHandler HandlerFor(
        ApplicationDbContext context,
        Guid userId,
        UserRole role) =>
        new(context, new FakeCurrentUser(userId, role));

    private static ApplicationDbContext Arrange(int activeTickets, int checkedInTickets, int cancelledTickets)
    {
        var context = TestDatabase.Create();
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
            },
            new User
            {
                Id = OtherOrganizerId,
                Name = "Other Organizer",
                Email = "other@eventticket.local",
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
            Status = EventStatus.Published,
            StartDate = now.AddHours(1),
            EndDate = now.AddHours(5),
            RegistrationStartDate = now.AddDays(-30),
            RegistrationEndDate = now.AddDays(-1),
            CreatedDate = now.AddDays(-40)
        });

        var ticketIndex = 0;

        void AddTickets(int count, TicketStatus status)
        {
            for (var i = 0; i < count; i++)
            {
                ticketIndex++;
                var ticket = new Ticket
                {
                    EventId = EventId,
                    UserId = ParticipantId,
                    TicketNumber = $"EVT-2026-{ticketIndex:000000}",
                    QrToken = $"qr-token-{ticketIndex:000000}",
                    Status = status,
                    CreatedDate = now.AddDays(-20)
                };
                context.Tickets.Add(ticket);

                if (status is TicketStatus.CheckedIn)
                {
                    context.CheckIns.Add(new CheckInEntity
                    {
                        TicketId = ticket.Id,
                        CheckedInBy = StaffId,
                        CheckedInDate = now.AddMinutes(-ticketIndex)
                    });
                }
            }
        }

        AddTickets(activeTickets, TicketStatus.Active);
        AddTickets(checkedInTickets, TicketStatus.CheckedIn);
        AddTickets(cancelledTickets, TicketStatus.Cancelled);

        context.SaveChanges();
        context.ChangeTracker.Clear();
        return context;
    }
}
