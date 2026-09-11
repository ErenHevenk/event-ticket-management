using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using FeedbackEntity = EventTicket.Domain.Entities.Feedback;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// One completed event with an organizer, a second organizer who has nothing to do with it,
/// an admin, and whatever participants a test asks for.
///
/// The second organizer exists in every fixture on purpose: "can this person read it" is
/// only really answered when there is somebody in the database who should not be able to.
/// </summary>
public sealed class EventFixture : IDisposable
{
    private int _ticketCounter;

    private EventFixture(ApplicationDbContext context, EventStatus eventStatus)
    {
        Context = context;

        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.AddRange(
            NewUser(OrganizerId, "Olivia Organizer", "organizer@eventticket.local", UserRole.Organizer),
            NewUser(OtherOrganizerId, "Owen Organizer", "owen@eventticket.local", UserRole.Organizer),
            NewUser(AdminId, "System Admin", "admin@eventticket.local", UserRole.Admin));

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
            Status = eventStatus,
            StartDate = Now.AddDays(-2),
            EndDate = Now.AddDays(-2).AddHours(4),
            RegistrationStartDate = Now.AddDays(-30),
            RegistrationEndDate = Now.AddDays(-3),
            CreatedDate = Now.AddDays(-40)
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    public static DateTimeOffset Now => FakeClock.DefaultNow;

    public ApplicationDbContext Context { get; }

    public Guid EventId { get; } = Guid.CreateVersion7();

    public Guid OrganizerId { get; } = Guid.CreateVersion7();

    /// <summary>An organizer of other events, who must not be able to read this one.</summary>
    public Guid OtherOrganizerId { get; } = Guid.CreateVersion7();

    public Guid AdminId { get; } = Guid.CreateVersion7();

    public static EventFixture Completed() => new(TestDatabase.Create(), EventStatus.Completed);

    /// <summary>The same fixture with the event in some other state - a draft, say.</summary>
    public static EventFixture WithStatus(EventStatus status) => new(TestDatabase.Create(), status);

    /// <summary>Adds a participant who held a seat, and returns their id.</summary>
    public Guid AddParticipant(string name, TicketStatus ticketStatus = TicketStatus.CheckedIn)
    {
        var userId = Guid.CreateVersion7();
        var number = ++_ticketCounter;

        Context.Users.Add(NewUser(
            userId, name, $"participant{number}@eventticket.local", UserRole.Participant));

        Context.Tickets.Add(new Ticket
        {
            EventId = EventId,
            UserId = userId,
            TicketNumber = $"EVT-2026-{number:D6}",
            QrToken = $"qr-token-{number:D6}",
            Status = ticketStatus,
            CreatedDate = Now.AddDays(-20)
        });

        Context.SaveChanges();
        Context.ChangeTracker.Clear();

        return userId;
    }

    /// <summary>
    /// Writes a review straight to the store, skipping the submit handler. These tests are
    /// about reading, so the rules that govern writing are somebody else's test.
    /// </summary>
    public Guid AddFeedback(Guid userId, int rating, string? comment, DateTimeOffset? createdDate = null)
    {
        var feedback = new FeedbackEntity
        {
            EventId = EventId,
            UserId = userId,
            Rating = rating,
            Comment = comment,
            CreatedDate = createdDate ?? Now
        };

        Context.Feedbacks.Add(feedback);
        Context.SaveChanges();
        Context.ChangeTracker.Clear();

        return feedback.Id;
    }

    public FakeCurrentUser AsOrganizer() => new(OrganizerId, UserRole.Organizer);

    public FakeCurrentUser AsOtherOrganizer() => new(OtherOrganizerId, UserRole.Organizer);

    public FakeCurrentUser AsAdmin() => new(AdminId, UserRole.Admin);

    public void Dispose() => Context.Dispose();

    private static User NewUser(Guid id, string name, string email, UserRole role) => new()
    {
        Id = id,
        Name = name,
        Email = email,
        PasswordHash = "hash",
        Role = role,
        CreatedDate = Now
    };
}
