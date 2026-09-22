using EventTicket.Application.Features.Tickets.Queries.GetUserTickets;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

public class GetUserTicketsQueryHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OtherUserId = Guid.CreateVersion7();

    [Fact]
    public async Task Returns_the_callers_tickets_newest_first()
    {
        var now = FakeClock.DefaultNow;
        await using var context = Arrange(
            (ParticipantId, "EVT-2026-000001", TicketStatus.Active, now.AddDays(-2)),
            (ParticipantId, "EVT-2026-000002", TicketStatus.CheckedIn, now));

        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetUserTicketsQuery(), CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal("EVT-2026-000002", result.ElementAt(0).TicketNumber);
        Assert.Equal("EVT-2026-000001", result.ElementAt(1).TicketNumber);
    }

    [Fact]
    public async Task Returns_the_events_own_cover_photograph()
    {
        var now = FakeClock.DefaultNow;
        await using var context = Arrange((ParticipantId, "EVT-2026-000001", TicketStatus.Active, now));

        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetUserTicketsQuery(), CancellationToken.None);

        var ticket = Assert.Single(result);
        Assert.Equal("https://cdn.example.com/events/cover.jpg", ticket.EventCoverImageUrl);
    }

    [Fact]
    public async Task Returns_the_events_own_status()
    {
        var now = FakeClock.DefaultNow;
        await using var context = Arrange((ParticipantId, "EVT-2026-000001", TicketStatus.Active, now));

        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetUserTicketsQuery(), CancellationToken.None);

        var ticket = Assert.Single(result);
        Assert.Equal(EventStatus.Published, ticket.EventStatus);
    }

    [Fact]
    public async Task Does_not_return_another_users_tickets()
    {
        var now = FakeClock.DefaultNow;
        await using var context = Arrange(
            (ParticipantId, "EVT-2026-000001", TicketStatus.Active, now),
            (OtherUserId, "EVT-2026-000002", TicketStatus.Active, now));

        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetUserTicketsQuery(), CancellationToken.None);

        var ticket = Assert.Single(result);
        Assert.Equal("EVT-2026-000001", ticket.TicketNumber);
    }

    [Fact]
    public async Task Does_not_list_tickets_for_a_cancelled_event()
    {
        var now = FakeClock.DefaultNow;
        await using var context = ArrangeWithEventStatus(
            EventStatus.Cancelled,
            (ParticipantId, "EVT-2026-000001", TicketStatus.Active, now));

        var result = await HandlerFor(context).Handle(new GetUserTicketsQuery(), CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task Returns_an_empty_list_when_the_caller_holds_no_tickets()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetUserTicketsQuery(), CancellationToken.None);

        Assert.Empty(result);
    }

    // -----------------------------------------------------------------------------------

    private static GetUserTicketsQueryHandler HandlerFor(ApplicationDbContext context) =>
        new(context, new FakeCurrentUser(ParticipantId, UserRole.Participant));

    private static ApplicationDbContext Arrange(
        params (Guid OwnerId, string TicketNumber, TicketStatus Status, DateTimeOffset CreatedDate)[] tickets) =>
        ArrangeWithEventStatus(EventStatus.Published, tickets);

    private static ApplicationDbContext ArrangeWithEventStatus(
        EventStatus eventStatus,
        params (Guid OwnerId, string TicketNumber, TicketStatus Status, DateTimeOffset CreatedDate)[] tickets)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User { Id = ParticipantId, Name = "Pat Participant", Email = "participant@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
            new User { Id = OtherUserId, Name = "Owen Other", Email = "owen@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
            new User { Id = organizerId, Name = "Olivia Organizer", Email = "organizer@eventticket.local", PasswordHash = "hash", Role = UserRole.Organizer, CreatedDate = now });

        context.Venues.Add(new Venue { Id = venueId, Name = "Main Auditorium", Address = "Somewhere", City = "İstanbul", Capacity = 500 });
        context.Categories.Add(new Category { Id = categoryId, Name = "Software" });

        context.Events.Add(new Event
        {
            Id = eventId,
            OrganizerId = organizerId,
            VenueId = venueId,
            CategoryId = categoryId,
            Title = "Angular and .NET Meetup",
            CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
            PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
            Capacity = 100,
            Status = eventStatus,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(10).AddHours(4),
            RegistrationStartDate = now.AddDays(-10),
            RegistrationEndDate = now.AddDays(5),
            CreatedDate = now.AddDays(-20)
        });

        foreach (var (ownerId, ticketNumber, status, createdDate) in tickets)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = eventId,
                UserId = ownerId,
                TicketNumber = ticketNumber,
                QrToken = $"qr-{ticketNumber}",
                Status = status,
                CreatedDate = createdDate
            });
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
