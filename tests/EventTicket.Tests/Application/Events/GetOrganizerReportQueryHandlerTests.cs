using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Application.Features.Events.Queries.GetOrganizerReport;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;
using FeedbackEntity = EventTicket.Domain.Entities.Feedback;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// The organizer report. Most of this is about two things the numbers must not do: count a
/// seat that was handed back, and answer for the page when the question was about the set.
/// </summary>
public class GetOrganizerReportQueryHandlerTests
{
    private static readonly Guid HalfSoldId = Guid.CreateVersion7();
    private static readonly Guid SoldOutId = Guid.CreateVersion7();
    private static readonly Guid OtherOrganizersId = Guid.CreateVersion7();

    // --- rule 11 -------------------------------------------------------------------------

    [Fact]
    public async Task Reports_only_the_callers_own_events()
    {
        await using var context = Arrange();

        var result = await Handler(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
        Assert.DoesNotContain(result.Items, row => row.EventId == OtherOrganizersId);
    }

    [Fact]
    public async Task An_admin_reports_on_every_event()
    {
        await using var context = Arrange();

        var result = await Handler(context, EventWorld.AdminId, UserRole.Admin)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Equal(3, result.TotalCount);
        Assert.Contains(result.Items, row => row.EventId == OtherOrganizersId);
    }

    // --- what counts as a held seat ------------------------------------------------------

    [Fact]
    public async Task A_cancelled_ticket_gives_its_seat_back()
    {
        // Rule 4's definition, the same one capacity is enforced with: the cancelled ticket
        // is reported, but it is not a seat.
        await using var context = Arrange();

        var row = await RowFor(context, HalfSoldId);

        Assert.Equal(50, row.SeatsTaken);
        Assert.Equal(3, row.CancelledTickets);
    }

    // --- the two rates, which is the whole point of ADR-0205 -----------------------------

    [Fact]
    public async Task Fill_and_turnout_answer_different_questions()
    {
        await using var context = Arrange();

        // Half the room sold, and every one of them came.
        var halfSold = await RowFor(context, HalfSoldId);

        Assert.Equal(50d, halfSold.FillRate);
        Assert.Equal(100d, halfSold.TurnoutRate);

        // The room sold out, and half of them did not turn up. The live dashboard would put
        // both of these events at 50% occupancy; they are not the same event.
        var soldOut = await RowFor(context, SoldOutId);

        Assert.Equal(100d, soldOut.FillRate);
        Assert.Equal(50d, soldOut.TurnoutRate);
    }

    [Fact]
    public async Task Turnout_is_zero_when_nobody_registered()
    {
        // Not 100%, which is where dividing by a zero denominator tends to land.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: HalfSoldId, capacity: 100));

        var row = await RowFor(context, HalfSoldId);

        Assert.Equal(0, row.SeatsTaken);
        Assert.Equal(0d, row.FillRate);
        Assert.Equal(0d, row.TurnoutRate);
    }

    // --- totals --------------------------------------------------------------------------

    [Fact]
    public async Task Totals_cover_every_event_not_only_the_page()
    {
        await using var context = Arrange();

        var result = await Handler(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(PageSize: 1), CancellationToken.None);

        // One row on the page, both events in the totals.
        Assert.Single(result.Items);
        Assert.Equal(2, result.Totals.EventCount);
        Assert.Equal(150, result.Totals.Capacity);
        Assert.Equal(100, result.Totals.SeatsTaken);
        Assert.Equal(75, result.Totals.CheckedIn);
    }

    [Fact]
    public async Task Total_rates_are_weighted_by_size_rather_than_averaged_across_rows()
    {
        await using var context = Arrange();

        var result = await Handler(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        // The rows read 50% and 100% fill. Averaging those two percentages would say 75%,
        // which weighs a 50-seat room the same as a 100-seat one. 100 seats of 150 is 66.7%.
        Assert.Equal(66.7d, result.Totals.FillRate);

        // Same argument for turnout: 75 of the 100 held seats came, not the (100 + 50) / 2
        // that averaging the rows would give.
        Assert.Equal(75d, result.Totals.TurnoutRate);
    }

    [Fact]
    public async Task An_organizer_with_no_events_reports_zeroes_rather_than_failing()
    {
        // SUM over no rows is NULL in SQL. This is the test that says so out loud.
        await using var context = EventWorld.Create();

        var result = await Handler(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Totals.EventCount);
        Assert.Equal(0, result.Totals.Capacity);
        Assert.Equal(0d, result.Totals.FillRate);
        Assert.Equal(0d, result.Totals.AverageRating);
    }

    // --- ratings -------------------------------------------------------------------------

    [Fact]
    public async Task A_rows_average_rating_comes_from_that_events_own_answers()
    {
        await using var context = Arrange();

        var row = await RowFor(context, HalfSoldId);

        // 5 and 4.
        Assert.Equal(2, row.FeedbackCount);
        Assert.Equal(4.5d, row.AverageRating);
    }

    [Fact]
    public async Task The_total_average_rating_is_weighted_by_how_many_answered()
    {
        await using var context = Arrange();

        var result = await Handler(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(), CancellationToken.None);

        // 5 + 4 on one event and 1 on the other: 10 over 3 answers, not the mean of 4.5 and
        // 1 that averaging the two rows would give.
        Assert.Equal(3, result.Totals.FeedbackCount);
        Assert.Equal(3.33d, result.Totals.AverageRating);
    }

    // --- the filters, which must match the grid's ----------------------------------------

    [Fact]
    public async Task Filters_by_status()
    {
        await using var context = Arrange();

        var result = await Handler(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(Status: EventStatus.Published), CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Totals.EventCount);
    }

    [Fact]
    public async Task Filters_by_search_and_the_totals_follow_the_filter()
    {
        await using var context = Arrange();

        var result = await Handler(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerReportQuery(Search: "sold out"), CancellationToken.None);

        Assert.Equal(SoldOutId, Assert.Single(result.Items).EventId);

        // The totals describe the filtered set, not everything the organizer runs.
        Assert.Equal(1, result.Totals.EventCount);
        Assert.Equal(50, result.Totals.Capacity);
    }

    // -------------------------------------------------------------------------------------

    private static GetOrganizerReportQueryHandler Handler(
        ApplicationDbContext context, Guid userId, UserRole role) =>
        new(context, new FakeCurrentUser(userId, role));

    private static async Task<EventReportRowDto> RowFor(ApplicationDbContext context, Guid eventId)
    {
        var result = await Handler(context, EventWorld.AdminId, UserRole.Admin)
            .Handle(new GetOrganizerReportQuery(PageSize: 100), CancellationToken.None);

        return Assert.Single(result.Items, row => row.EventId == eventId);
    }

    /// <summary>
    /// Two events for one organizer and one for another.
    ///
    /// "Half Sold Workshop" holds 100 and sold 50, all of whom came, plus three tickets that
    /// were handed back. "Sold Out Summit" holds 50, sold all of them, and half turned up.
    /// The two together make the weighting arguments above testable with numbers a reader can
    /// check in their head.
    /// </summary>
    private static ApplicationDbContext Arrange()
    {
        var context = EventWorld.Create();

        context.Seed(
            EventWorld.NewEvent(
                id: HalfSoldId,
                title: "Half Sold Workshop",
                capacity: 100,
                status: EventStatus.Completed,
                startHour: 10,
                endHour: 12),
            EventWorld.NewEvent(
                id: SoldOutId,
                title: "Sold Out Summit",
                capacity: 50,
                status: EventStatus.Completed,
                venueId: EventWorld.SmallRoomId,
                startHour: 13,
                endHour: 15),
            EventWorld.NewEvent(
                id: OtherOrganizersId,
                organizerId: EventWorld.OtherOrganizerId,
                title: "Jazz Night",
                capacity: 40,
                status: EventStatus.Cancelled,
                venueId: EventWorld.SmallRoomId,
                startHour: 16,
                endHour: 18));

        // Half Sold: 50 held seats, every one of them checked in, and 3 given back.
        AddTickets(context, HalfSoldId, TicketStatus.CheckedIn, 50);
        AddTickets(context, HalfSoldId, TicketStatus.Cancelled, 3);

        // Sold Out: 50 held seats, 25 of them through the door.
        AddTickets(context, SoldOutId, TicketStatus.CheckedIn, 25);
        AddTickets(context, SoldOutId, TicketStatus.Active, 25);

        // Somebody else's event, to prove the totals never reach it.
        AddTickets(context, OtherOrganizersId, TicketStatus.CheckedIn, 40);

        AddFeedback(context, HalfSoldId, 5, 4);
        AddFeedback(context, SoldOutId, 1);
        AddFeedback(context, OtherOrganizersId, 5, 5, 5);

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }

    private static void AddTickets(
        ApplicationDbContext context, Guid eventId, TicketStatus status, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var id = Guid.CreateVersion7();

            context.Tickets.Add(new Ticket
            {
                Id = id,
                EventId = eventId,
                UserId = EventWorld.ParticipantId,
                TicketNumber = id.ToString("N")[..16],
                QrToken = id.ToString("N"),
                Status = status,
                CreatedDate = EventWorld.Now
            });
        }
    }

    private static void AddFeedback(ApplicationDbContext context, Guid eventId, params int[] ratings)
    {
        foreach (var rating in ratings)
        {
            context.Feedbacks.Add(new FeedbackEntity
            {
                Id = Guid.CreateVersion7(),
                EventId = eventId,
                UserId = Guid.CreateVersion7(),
                Rating = rating,
                CreatedDate = EventWorld.Now
            });
        }
    }
}
