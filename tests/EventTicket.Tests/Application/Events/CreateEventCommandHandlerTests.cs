using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Events.Commands.CreateEvent;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// Creating an event: it always lands as a Draft, and the two things that can refuse it are
/// the venue being too small and the room being taken.
/// </summary>
public class CreateEventCommandHandlerTests
{
    [Fact]
    public async Task Creates_the_event_as_a_draft_owned_by_the_caller()
    {
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        var result = await handler.Handle(Command(), CancellationToken.None);

        Assert.Equal(EventStatus.Draft, result.Status);
        Assert.Equal(EventWorld.OrganizerId, result.OrganizerId);
        Assert.Equal("Olivia Organizer", result.OrganizerName);
        Assert.Equal("Main Auditorium", result.VenueName);
        Assert.Equal("Software", result.CategoryName);
        Assert.Equal(250, result.VenueCapacity);
        Assert.Equal(EventWorld.Now, result.CreatedDate);
    }

    [Fact]
    public async Task Stores_the_text_trimmed_and_a_blank_description_as_nothing()
    {
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            Command() with
            {
                Title = "  Angular Meetup  ",
                Description = "   ",
                CoverImageUrl = "  https://cdn.example.com/events/cover.jpg  ",
                PosterImageUrl = "  https://cdn.example.com/events/poster.jpg  "
            },
            CancellationToken.None);

        Assert.Equal("Angular Meetup", result.Title);
        Assert.Null(result.Description);

        // Trimmed, not Cleaned: a required photograph is trimmed and stored, never turned into
        // null. A blank one never reaches here - the validator refuses it (ADR-0212).
        Assert.Equal("https://cdn.example.com/events/cover.jpg", result.CoverImageUrl);
        Assert.Equal("https://cdn.example.com/events/poster.jpg", result.PosterImageUrl);
    }

    [Fact]
    public async Task Refuses_an_event_larger_than_the_venue()
    {
        // Workshop Room B holds 40.
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            Command() with { VenueId = EventWorld.SmallRoomId, Capacity = 41 },
            CancellationToken.None));

        Assert.Empty(context.Events);
    }

    [Fact]
    public async Task Accepts_an_event_that_exactly_fills_the_venue()
    {
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            Command() with { VenueId = EventWorld.SmallRoomId, Capacity = 40 },
            CancellationToken.None);

        Assert.Equal(40, result.Capacity);
    }

    [Fact]
    public async Task Reports_an_unknown_venue_as_not_found()
    {
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            Command() with { VenueId = Guid.CreateVersion7() }, CancellationToken.None));
    }

    [Fact]
    public async Task Reports_an_unknown_category_as_not_found()
    {
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            Command() with { CategoryId = Guid.CreateVersion7() }, CancellationToken.None));
    }

    // --- the double-booking check -------------------------------------------------------

    [Fact]
    public async Task Refuses_a_room_that_is_already_taken()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(
            title: "Jazz Night", status: EventStatus.Published, startHour: 10, endHour: 14));

        var handler = HandlerFor(context);

        var error = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            Command(startHour: 12, endHour: 16), CancellationToken.None));

        // The message names the event in the way, which is the difference between a refusal
        // an organizer can act on and one they have to investigate.
        Assert.Contains("Jazz Night", error.Message);
    }

    [Fact]
    public async Task A_draft_does_not_reserve_the_room()
    {
        // Two organizers may both be sketching the same evening. Whoever publishes first
        // takes it; until then neither is holding anything.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(
            title: "Someone else's draft", status: EventStatus.Draft, startHour: 10, endHour: 14));

        var handler = HandlerFor(context);

        var result = await handler.Handle(Command(startHour: 12, endHour: 16), CancellationToken.None);

        Assert.Equal(EventStatus.Draft, result.Status);
        Assert.Equal(2, context.Events.Count());
    }

    [Fact]
    public async Task A_cancelled_event_gives_the_room_back()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(
            title: "Called off", status: EventStatus.Cancelled, startHour: 10, endHour: 14));

        var handler = HandlerFor(context);

        var result = await handler.Handle(Command(startHour: 10, endHour: 14), CancellationToken.None);

        Assert.Equal(EventWorld.MainHallId, result.VenueId);
    }

    [Fact]
    public async Task Back_to_back_bookings_are_allowed()
    {
        // The query has to agree with EventRules.Overlaps about the boundary. It is written
        // out in SQL terms and cannot call the rule, so this test is what pins them together.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(
            title: "Morning workshop", status: EventStatus.Published, startHour: 10, endHour: 12));

        var handler = HandlerFor(context);

        var result = await handler.Handle(Command(startHour: 12, endHour: 14), CancellationToken.None);

        Assert.Equal("Angular and .NET Meetup", result.Title);
    }

    [Fact]
    public async Task Another_room_at_the_same_hour_is_free()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(status: EventStatus.Published, startHour: 10, endHour: 14));

        var handler = HandlerFor(context);

        var result = await handler.Handle(
            Command(startHour: 10, endHour: 14) with { VenueId = EventWorld.SmallRoomId, Capacity = 40 },
            CancellationToken.None);

        Assert.Equal(EventWorld.SmallRoomId, result.VenueId);
    }


    [Fact]
    public async Task Stores_the_attendee_details_the_organizer_asked_for()
    {
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            Command(requiredFields: [AttendeeField.Gender, AttendeeField.Nationality]),
            CancellationToken.None);

        Assert.Equal(
            [
                AttendeeField.FirstName,
                AttendeeField.Gender,
                AttendeeField.Nationality,
                AttendeeField.Surname
            ],
            result.RequiredAttendeeFields.OrderBy(field => field.ToString()));
    }

    [Fact]
    public async Task An_event_that_asks_for_nothing_still_collects_the_two_names()
    {
        // A ticket bought for a friend has no profile to take a name from, and a ticket with
        // nobody's name on it is of no use at the door.
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            Command(requiredFields: []),
            CancellationToken.None);

        Assert.Equal(
            [AttendeeField.FirstName, AttendeeField.Surname],
            result.RequiredAttendeeFields);
    }

    [Fact]
    public async Task Asking_for_the_id_number_is_what_puts_it_on_the_event_and_nothing_else()
    {
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        var asked = await handler.Handle(
            Command(requiredFields: [AttendeeField.IdNumber]),
            CancellationToken.None);

        var notAsked = await handler.Handle(
            Command(startHour: 16, endHour: 18) with { Title = "Second" },
            CancellationToken.None);

        Assert.Contains(AttendeeField.IdNumber, asked.RequiredAttendeeFields);
        Assert.DoesNotContain(AttendeeField.IdNumber, notAsked.RequiredAttendeeFields);
    }

    [Fact]
    public async Task Writes_one_row_per_field_and_no_duplicates()
    {
        await using var context = EventWorld.Create();
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            Command(requiredFields: [AttendeeField.Gender, AttendeeField.Gender, AttendeeField.FirstName]),
            CancellationToken.None);

        var rows = context.EventRequiredFields.Where(row => row.EventId == result.Id).ToList();

        Assert.Equal(3, rows.Count);
        Assert.Equal(rows.Count, rows.Select(row => row.Field).Distinct().Count());
    }


    [Fact]
    public async Task Stores_the_price_the_organizer_typed()
    {
        await using var context = EventWorld.Create();

        var result = await HandlerFor(context).Handle(
            Command(price: 249.50m), CancellationToken.None);

        Assert.Equal(249.50m, result.Price);
    }

    [Fact]
    public async Task An_event_with_no_price_is_free_rather_than_unpriced()
    {
        // Zero is the default and the normal case - ADR-0020 section 3. There is no null to
        // mean "not decided", because that was never true of an event.
        await using var context = EventWorld.Create();

        var result = await HandlerFor(context).Handle(Command(), CancellationToken.None);

        Assert.Equal(0m, result.Price);
        Assert.False(EventRules.IsPaid(result.Price));
    }

    [Fact]
    public async Task Keeps_the_price_exact_rather_than_rounding_it_through_a_double()
    {
        // 0.1 + 0.2 is the reason this column is decimal. A price that survives the round trip
        // to two places is the whole guarantee Intern 4 reconciles totals against.
        await using var context = EventWorld.Create();

        var result = await HandlerFor(context).Handle(
            Command(price: 19.99m), CancellationToken.None);

        Assert.Equal(19.99m, result.Price);
        Assert.Equal(19.99m, context.Events.Single(e => e.Id == result.Id).Price);
    }

    // -----------------------------------------------------------------------------------

    private static CreateEventCommandHandler HandlerFor(ApplicationDbContext context) =>
        new(context,
            new FakeCurrentUser(EventWorld.OrganizerId, UserRole.Organizer),
            new FakeClock());

    private static CreateEventCommand Command(
        int startHour = 10,
        int endHour = 14,
        decimal price = 0m,
        IReadOnlyList<AttendeeField>? requiredFields = null) =>
        new(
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
}
