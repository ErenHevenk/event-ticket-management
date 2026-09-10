using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Events.Commands.UpdateEvent;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// Editing an event. Beyond ownership, the two refusals worth having are the venue it no
/// longer fits in and the tickets that have already been issued against its capacity.
/// </summary>
public class UpdateEventCommandHandlerTests
{
    private static readonly Guid EventId = Guid.CreateVersion7();

    [Fact]
    public async Task Saves_the_new_details()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var result = await HandlerFor(context).Handle(
            Command() with { Title = "  Renamed Meetup  ", CategoryId = EventWorld.MusicId, Capacity = 120 },
            CancellationToken.None);

        Assert.Equal("Renamed Meetup", result.Title);
        Assert.Equal("Music", result.CategoryName);
        Assert.Equal(120, result.Capacity);
    }

    [Fact]
    public async Task The_status_is_not_touched_by_an_edit()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));

        var result = await HandlerFor(context).Handle(Command(), CancellationToken.None);

        Assert.Equal(EventStatus.Published, result.Status);
    }

    [Fact]
    public async Task An_organizer_cannot_edit_somebody_elses_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            HandlerFor(context, EventWorld.OtherOrganizerId).Handle(Command(), CancellationToken.None));
    }

    [Fact]
    public async Task An_admin_can_edit_anybody_s_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var result = await HandlerFor(context, EventWorld.AdminId, UserRole.Admin)
            .Handle(Command() with { Title = "Corrected by an admin" }, CancellationToken.None);

        Assert.Equal("Corrected by an admin", result.Title);
    }

    [Theory]
    [InlineData(EventStatus.Completed)]
    [InlineData(EventStatus.Cancelled)]
    public async Task A_finished_or_called_off_event_is_not_rewritten(EventStatus status)
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: status));

        await Assert.ThrowsAsync<ConflictException>(() =>
            HandlerFor(context).Handle(
                Command() with { Title = "Rewriting history" }, CancellationToken.None));

        Assert.Equal("Angular and .NET Meetup", context.Events.Single().Title);
    }

    [Fact]
    public async Task Refuses_a_capacity_the_venue_cannot_hold()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context).Handle(
            Command() with { VenueId = EventWorld.SmallRoomId, Capacity = 41 },
            CancellationToken.None));
    }

    // --- capacity against tickets already issued ----------------------------------------

    [Fact]
    public async Task Refuses_a_capacity_below_the_tickets_already_held()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));
        AddTickets(context, active: 12, checkedIn: 3, cancelled: 0);

        var error = await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context).Handle(
            Command() with { Capacity = 14 }, CancellationToken.None));

        Assert.Contains("15", error.Message);
        Assert.Equal(100, context.Events.Single().Capacity);
    }

    [Fact]
    public async Task Accepts_a_capacity_equal_to_the_tickets_already_held()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));
        AddTickets(context, active: 12, checkedIn: 3, cancelled: 0);

        var result = await HandlerFor(context).Handle(
            Command() with { Capacity = 15 }, CancellationToken.None);

        Assert.Equal(15, result.Capacity);
    }

    [Fact]
    public async Task A_cancelled_ticket_gave_its_seat_back_and_does_not_hold_capacity()
    {
        // Capacity counts seats that are held, not rows that exist.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));
        AddTickets(context, active: 5, checkedIn: 0, cancelled: 20);

        var result = await HandlerFor(context).Handle(
            Command() with { Capacity = 5 }, CancellationToken.None);

        Assert.Equal(5, result.Capacity);
    }

    // --- the double-booking check on an edit --------------------------------------------

    [Fact]
    public async Task Refuses_a_move_into_a_room_that_is_taken()
    {
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(id: EventId, startHour: 16, endHour: 18),
            EventWorld.NewEvent(title: "Jazz Night", status: EventStatus.Published, startHour: 10, endHour: 14));

        var error = await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context).Handle(
            Command(startHour: 12, endHour: 15), CancellationToken.None));

        Assert.Contains("Jazz Night", error.Message);
    }

    [Fact]
    public async Task An_event_does_not_collide_with_itself()
    {
        // Saving a published event without moving it must not report its own slot as taken.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published, startHour: 10, endHour: 14));

        var result = await HandlerFor(context).Handle(
            Command(startHour: 10, endHour: 14) with { Title = "Same slot, new title" },
            CancellationToken.None);

        Assert.Equal("Same slot, new title", result.Title);
    }

    // --- the claim is serialized, not only checked ---------------------------------------

    [Fact]
    public async Task Editing_an_event_that_holds_a_room_takes_the_lock_on_it()
    {
        // Moving a published event is a claim on the room it is moving into, so it has to
        // serialize against a publish arriving at the same instant. See ADR-0203.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));

        var venueLock = new FakeRowLock();

        await HandlerFor(context, venueLock: venueLock).Handle(Command(), CancellationToken.None);

        Assert.Equal(EventWorld.MainHallId, Assert.Single(venueLock.LockedVenues));
        Assert.Equal(1, venueLock.Commits);
    }

    [Fact]
    public async Task Editing_a_draft_takes_no_lock_at_all()
    {
        // A draft holds nothing, so there is nothing to serialize against and no reason to
        // open a transaction. ADR-0201 is what makes that safe.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Draft));

        var venueLock = new FakeRowLock();

        await HandlerFor(context, venueLock: venueLock).Handle(Command(), CancellationToken.None);

        Assert.Empty(venueLock.LockedVenues);
        Assert.Equal(0, venueLock.Commits);
    }

    [Fact]
    public async Task A_refused_edit_never_commits_the_lock()
    {
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(id: EventId, status: EventStatus.Published, startHour: 16, endHour: 18),
            EventWorld.NewEvent(title: "Jazz Night", status: EventStatus.Published, startHour: 10, endHour: 14));

        var venueLock = new FakeRowLock();

        await Assert.ThrowsAsync<ConflictException>(() =>
            HandlerFor(context, venueLock: venueLock)
                .Handle(Command(startHour: 12, endHour: 15), CancellationToken.None));

        Assert.Single(venueLock.LockedVenues);
        Assert.Equal(0, venueLock.Commits);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = EventWorld.Create();

        await Assert.ThrowsAsync<NotFoundException>(() => HandlerFor(context).Handle(
            Command() with { Id = Guid.CreateVersion7() }, CancellationToken.None));
    }


    [Fact]
    public async Task Changes_the_attendee_details_while_the_event_is_still_a_draft()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, requiredFields: [AttendeeField.Gender]));

        var result = await HandlerFor(context).Handle(
            Command(requiredFields: [AttendeeField.Nationality]),
            CancellationToken.None);

        Assert.Contains(AttendeeField.Nationality, result.RequiredAttendeeFields);
        Assert.DoesNotContain(AttendeeField.Gender, result.RequiredAttendeeFields);
    }

    [Fact]
    public async Task Keeps_the_two_names_across_a_change_that_drops_everything_else()
    {
        // The delta is what makes this work. Clearing the collection and refilling it would
        // delete and re-insert (event_id, FirstName) in one SaveChanges, which is the same
        // key twice and something EF refuses to track.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(
            id: EventId,
            requiredFields: [AttendeeField.Gender, AttendeeField.IdNumber]));

        var result = await HandlerFor(context).Handle(
            Command(requiredFields: []),
            CancellationToken.None);

        Assert.Equal(
            [AttendeeField.FirstName, AttendeeField.Surname],
            result.RequiredAttendeeFields.OrderBy(field => field.ToString()));
    }

    [Fact]
    public async Task Refuses_to_change_the_attendee_details_once_the_event_has_been_submitted()
    {
        // Submission is the seam (ADR-0207). Tickets are issued against the set, and a field
        // added afterwards is one that forty existing tickets have no answer for.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(
            id: EventId,
            status: EventStatus.Published,
            requiredFields: [AttendeeField.Gender]));

        await Assert.ThrowsAsync<ConflictException>(() => HandlerFor(context).Handle(
            Command(requiredFields: [AttendeeField.Gender, AttendeeField.Nationality]),
            CancellationToken.None));

        var stored = context.EventRequiredFields.Where(row => row.EventId == EventId).ToList();
        Assert.DoesNotContain(AttendeeField.Nationality, stored.Select(row => row.Field));
    }

    [Fact]
    public async Task Lets_a_published_event_be_edited_when_it_re_sends_the_same_details()
    {
        // The form posts every field on every save, so an unchanged set must not be read as
        // an attempt to change one. Without the set comparison this is a 409 on a rename.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(
            id: EventId,
            status: EventStatus.Published,
            requiredFields: [AttendeeField.Gender]));

        var result = await HandlerFor(context).Handle(
            Command(requiredFields: [AttendeeField.Surname, AttendeeField.Gender, AttendeeField.FirstName])
                with { Title = "Renamed" },
            CancellationToken.None);

        Assert.Equal("Renamed", result.Title);
    }


    [Fact]
    public async Task Changes_the_price()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var result = await HandlerFor(context).Handle(
            Command(price: 75m), CancellationToken.None);

        Assert.Equal(75m, result.Price);
    }

    [Fact]
    public async Task A_paid_event_can_be_made_free_again()
    {
        // Nothing in ADR-0020 fixes the price the way ADR-0207 fixes the attendee details, and
        // that is deliberate: a ticket carries what was paid for it, so lowering the price
        // cannot rewrite anybody's ticket. Pinning the test so a later change is a decision.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, price: 120m));

        var result = await HandlerFor(context).Handle(
            Command(price: 0m), CancellationToken.None);

        Assert.Equal(0m, result.Price);
    }

    // -----------------------------------------------------------------------------------

    private static UpdateEventCommandHandler HandlerFor(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Organizer,
        FakeRowLock? venueLock = null) =>
        new(context,
            new FakeCurrentUser(userId ?? EventWorld.OrganizerId, role),
            venueLock ?? new FakeRowLock());

    private static UpdateEventCommand Command(
        int startHour = 10,
        int endHour = 14,
        decimal price = 0m,
        IReadOnlyList<AttendeeField>? requiredFields = null) =>
        new(
            Id: EventId,
            VenueId: EventWorld.MainHallId,
            CategoryId: EventWorld.SoftwareId,
            Title: "Angular and .NET Meetup",
            Description: "Hands-on sessions.",
            CoverImageUrl: "https://cdn.example.com/events/cover.jpg",
            PosterImageUrl: "https://cdn.example.com/events/poster.jpg",
            StartDate: EventWorld.At(startHour),
            EndDate: EventWorld.At(endHour),
            RegistrationStartDate: EventWorld.Now,
            RegistrationEndDate: EventWorld.At(startHour),
            Capacity: 100,
            Price: price,
            RequiredAttendeeFields: requiredFields);

    private static void AddTickets(
        ApplicationDbContext context,
        int active,
        int checkedIn,
        int cancelled)
    {
        var number = 0;

        void AddRun(int count, TicketStatus status)
        {
            for (var i = 0; i < count; i++)
            {
                number++;

                context.Tickets.Add(new Ticket
                {
                    EventId = EventId,
                    UserId = EventWorld.ParticipantId,
                    TicketNumber = $"EVT-2026-{number:000000}",
                    QrToken = $"qr-token-{number:000000}",
                    Status = status,
                    CreatedDate = EventWorld.Now
                });
            }
        }

        AddRun(active, TicketStatus.Active);
        AddRun(checkedIn, TicketStatus.CheckedIn);
        AddRun(cancelled, TicketStatus.Cancelled);

        context.SaveChanges();
        context.ChangeTracker.Clear();
    }
}
