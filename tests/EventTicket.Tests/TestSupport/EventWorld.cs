using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// The cast the event tests share: two organizers, an admin, a participant, two venues of
/// different sizes and two categories.
///
/// Seven test classes need the same background, and repeating it in each of them is how two
/// of them end up with subtly different venue capacities and a failure nobody can read.
/// Each test still builds its own events, because those are the thing under test.
/// </summary>
internal static class EventWorld
{
    public static readonly Guid OrganizerId = Guid.CreateVersion7();
    public static readonly Guid OtherOrganizerId = Guid.CreateVersion7();
    public static readonly Guid AdminId = Guid.CreateVersion7();
    public static readonly Guid ParticipantId = Guid.CreateVersion7();

    /// <summary>250 seats.</summary>
    public static readonly Guid MainHallId = Guid.CreateVersion7();

    /// <summary>40 seats, so "does not fit" needs no special setup.</summary>
    public static readonly Guid SmallRoomId = Guid.CreateVersion7();

    public static readonly Guid SoftwareId = Guid.CreateVersion7();
    public static readonly Guid MusicId = Guid.CreateVersion7();

    public static readonly DateTimeOffset Now = FakeClock.DefaultNow;

    /// <summary>A moment on the day the events are scheduled, so the hours read plainly.</summary>
    public static DateTimeOffset At(int hour) => Now.AddDays(30).Date.AddHours(hour).ToUniversalTime();

    public static ApplicationDbContext Create()
    {
        var context = TestDatabase.Create();

        context.Users.AddRange(
            NewUser(OrganizerId, "Olivia Organizer", "organizer@eventticket.local", UserRole.Organizer),
            NewUser(OtherOrganizerId, "Otto Organizer", "otto@eventticket.local", UserRole.Organizer),
            NewUser(AdminId, "System Admin", "admin@eventticket.local", UserRole.Admin),
            NewUser(ParticipantId, "Pat Participant", "participant@eventticket.local", UserRole.Participant));

        context.Venues.AddRange(
            new Venue
            {
                Id = MainHallId,
                Name = "Main Auditorium",
                Address = "Teknopark Istanbul, Pendik",
                City = "İstanbul",
                Capacity = 250
            },
            new Venue
            {
                Id = SmallRoomId,
                Name = "Workshop Room B",
                Address = "Teknopark Istanbul, Pendik",
                City = "İstanbul",
                Capacity = 40
            });

        context.Categories.AddRange(
            new Category { Id = SoftwareId, Name = "Software" },
            new Category { Id = MusicId, Name = "Music" });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }

    /// <summary>
    /// An event with a coherent schedule, so a test only states the parts it cares about.
    /// </summary>
    public static Event NewEvent(
        Guid? id = null,
        Guid? organizerId = null,
        Guid? venueId = null,
        Guid? categoryId = null,
        string title = "Angular and .NET Meetup",
        int capacity = 100,
        EventStatus status = EventStatus.Draft,
        int startHour = 10,
        int endHour = 14,
        decimal price = 0m,
        // Deliberately different from each other, so a projection that returns the cover where
        // the poster belongs shows up as a wrong value rather than an equal one.
        string coverImageUrl = "https://cdn.example.com/events/cover.jpg",
        string posterImageUrl = "https://cdn.example.com/events/poster.jpg",
        IReadOnlyList<AttendeeField>? requiredFields = null)
    {
        var start = At(startHour);

        return new Event
        {
            Id = id ?? Guid.CreateVersion7(),
            OrganizerId = organizerId ?? OrganizerId,
            VenueId = venueId ?? MainHallId,
            CategoryId = categoryId ?? SoftwareId,
            Title = title,
            CoverImageUrl = coverImageUrl,
            PosterImageUrl = posterImageUrl,
            Capacity = capacity,
            Price = price,
            Status = status,
            StartDate = start,
            EndDate = At(endHour),
            RegistrationStartDate = Now,
            RegistrationEndDate = start,
            // Normalized, so a seeded event carries the two names the way a real one does.
            RequiredFields = [.. AttendeeFieldRules
                .Normalize(requiredFields)
                .Select(field => new EventRequiredField { Field = field })],
            CreatedDate = Now
        };
    }

    /// <summary>Named Seed rather than Add so it cannot be confused with DbContext.Add.</summary>
    public static void Seed(this ApplicationDbContext context, params Event[] events)
    {
        context.Events.AddRange(events);
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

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
