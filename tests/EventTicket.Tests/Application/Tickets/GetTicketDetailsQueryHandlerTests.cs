using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Tickets.Queries.GetTicketDetails;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

public class GetTicketDetailsQueryHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OtherUserId = Guid.CreateVersion7();
    private static readonly Guid TicketId = Guid.CreateVersion7();

    [Fact]
    public async Task Returns_the_ticket_with_its_qr_image()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        var result = await handler.Handle(new GetTicketDetailsQuery(TicketId), CancellationToken.None);

        Assert.Equal(TicketId, result.Id);
        Assert.Equal("EVT-2026-000001", result.TicketNumber);
        Assert.Equal("Pat Participant", result.AttendeeName);
        Assert.Equal("Software", result.EventCategory);
        Assert.Equal(TicketStatus.Active, result.Status);
        Assert.StartsWith("data:image/png;base64,", result.QrCodeImage);

        // #198: the cover, not the poster - the fixture below gives the event two different
        // URLs so a handler accidentally reading PosterImageUrl would fail here, not pass by
        // coincidence.
        Assert.Equal("https://cdn.example.com/events/cover.jpg", result.EventCoverImageUrl);
    }

    [Fact]
    public async Task Refuses_to_return_somebody_elses_ticket()
    {
        await using var context = Arrange();
        var handler = new GetTicketDetailsQueryHandler(
            context, new FakeCurrentUser(OtherUserId, UserRole.Participant), new FakeQrCodeGenerator());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new GetTicketDetailsQuery(TicketId), CancellationToken.None));
    }

    [Fact]
    public async Task Does_not_return_a_ticket_whose_event_was_cancelled()
    {
        await using var context = Arrange(EventStatus.Cancelled);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetTicketDetailsQuery(TicketId), CancellationToken.None));
    }

    [Fact]
    public async Task Reports_an_unknown_ticket_as_not_found()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetTicketDetailsQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    // -----------------------------------------------------------------------------------

    private static GetTicketDetailsQueryHandler HandlerFor(ApplicationDbContext context) =>
        new(context, new FakeCurrentUser(ParticipantId, UserRole.Participant), new FakeQrCodeGenerator());

    private static ApplicationDbContext Arrange(EventStatus eventStatus = EventStatus.Published)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();
        var eventId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User { Id = ParticipantId, Name = "Pat Participant", Email = "participant@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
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

        context.Tickets.Add(new Ticket
        {
            Id = TicketId,
            EventId = eventId,
            UserId = ParticipantId,
            TicketNumber = "EVT-2026-000001",
            QrToken = "qr-token-000001",
            Status = TicketStatus.Active,
            CreatedDate = now
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
