using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Tickets.Commands.CancelTicket;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

public class CancelTicketCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OtherUserId = Guid.CreateVersion7();
    private static readonly Guid TicketId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Cancels_an_active_ticket()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var handler = HandlerFor(context);

        await handler.Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        var stored = Assert.Single(context.Tickets);
        Assert.Equal(TicketStatus.Cancelled, stored.Status);
    }

    [Fact]
    public async Task Refuses_to_cancel_a_ticket_that_was_already_checked_in()
    {
        await using var context = Arrange(TicketStatus.CheckedIn, ownerId: ParticipantId);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new CancelTicketCommand(TicketId), CancellationToken.None));

        Assert.Equal(TicketStatus.CheckedIn, Assert.Single(context.Tickets).Status);
    }

    [Fact]
    public async Task Refuses_to_cancel_a_ticket_that_is_already_cancelled()
    {
        await using var context = Arrange(TicketStatus.Cancelled, ownerId: ParticipantId);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(
            () => handler.Handle(new CancelTicketCommand(TicketId), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_to_cancel_somebody_elses_ticket()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: OtherUserId);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => handler.Handle(new CancelTicketCommand(TicketId), CancellationToken.None));

        Assert.Equal(TicketStatus.Active, Assert.Single(context.Tickets).Status);
    }

    [Fact]
    public async Task Reports_an_unknown_ticket_as_not_found()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new CancelTicketCommand(Guid.CreateVersion7()), CancellationToken.None));
    }

    // --- the audit trail -------------------------------------------------------------------

    [Fact]
    public async Task Records_the_cancellation_in_the_audit_trail()
    {
        await using var context = Arrange(TicketStatus.Active, ownerId: ParticipantId);
        var auditTrail = new AuditTrail();

        await HandlerFor(context, auditTrail: auditTrail)
            .Handle(new CancelTicketCommand(TicketId), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("TicketCancelled", recorded.Action);
        Assert.Equal("Ticket", recorded.EntityName);
        Assert.Equal(TicketId, recorded.EntityId);
    }

    [Fact]
    public async Task Records_nothing_when_the_cancellation_is_refused()
    {
        await using var context = Arrange(TicketStatus.CheckedIn, ownerId: ParticipantId);
        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context, auditTrail: auditTrail)
            .Handle(new CancelTicketCommand(TicketId), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    // -----------------------------------------------------------------------------------

    private static CancelTicketCommandHandler HandlerFor(
        ApplicationDbContext context,
        AuditTrail? auditTrail = null) =>
        new(context,
            new FakeCurrentUser(ParticipantId, UserRole.Participant),
            auditTrail ?? new AuditTrail());

    private static ApplicationDbContext Arrange(TicketStatus status, Guid ownerId)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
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
                Id = organizerId,
                Name = "Olivia Organizer",
                Email = "organizer@eventticket.local",
                PasswordHash = "hash",
                Role = UserRole.Organizer,
                CreatedDate = now
            });

        if (ownerId == OtherUserId)
        {
            context.Users.Add(new User
            {
                Id = OtherUserId,
                Name = "Owen Other",
                Email = "owen@eventticket.local",
                PasswordHash = "hash",
                Role = UserRole.Participant,
                CreatedDate = now
            });
        }

        context.Venues.Add(new Venue
        {
            Id = venueId,
            Name = "Main Auditorium",
            Address = "Somewhere",
            City = "İstanbul",
            Capacity = 500
        });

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
            Price = 0m,
            Status = EventStatus.Published,
            StartDate = now.AddDays(10),
            EndDate = now.AddDays(10).AddHours(4),
            RegistrationStartDate = now.AddDays(-10),
            RegistrationEndDate = now.AddDays(5),
            CreatedDate = now.AddDays(-20)
        });

        context.Tickets.Add(new Ticket
        {
            Id = TicketId,
            EventId = EventId,
            UserId = ownerId,
            TicketNumber = "EVT-2026-000001",
            QrToken = "qr-token-000001",
            Status = status,
            CreatedDate = now
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
