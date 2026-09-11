using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Events.Queries.GetEventById;
using EventTicket.Application.Features.Events.Queries.GetOrganizerEvents;
using EventTicket.Application.Features.Events.Queries.GetPublicEvents;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// Reading events. The rule under most of this is rule 1: a draft belongs to its organizer,
/// a submission belongs to its organizer and the Admin deciding about it, and to everybody
/// else neither exists.
/// </summary>
public class EventQueryHandlerTests
{
    private static readonly Guid DraftId = Guid.CreateVersion7();
    private static readonly Guid PublishedId = Guid.CreateVersion7();
    private static readonly Guid CancelledId = Guid.CreateVersion7();
    private static readonly Guid OtherOrganizersId = Guid.CreateVersion7();

    // --- one event ----------------------------------------------------------------------

    [Fact]
    public async Task Answers_a_published_event_to_a_participant()
    {
        await using var context = Arrange();

        var result = await ById(context, EventWorld.ParticipantId, UserRole.Participant)
            .Handle(new GetEventByIdQuery(PublishedId), CancellationToken.None);

        Assert.Equal("Istanbul Angular Summit", result.Title);
        Assert.Equal("Main Auditorium", result.VenueName);
        Assert.Equal(250, result.VenueCapacity);
    }

    [Fact]
    public async Task A_draft_is_not_found_by_a_participant()
    {
        // 404 rather than 403: a 403 would confirm that a draft with this id exists.
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            ById(context, EventWorld.ParticipantId, UserRole.Participant)
                .Handle(new GetEventByIdQuery(DraftId), CancellationToken.None));
    }

    [Fact]
    public async Task A_draft_is_not_found_by_another_organizer()
    {
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            ById(context, EventWorld.OtherOrganizerId, UserRole.Organizer)
                .Handle(new GetEventByIdQuery(DraftId), CancellationToken.None));
    }

    [Fact]
    public async Task A_draft_is_answered_to_its_own_organizer()
    {
        await using var context = Arrange();

        var result = await ById(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetEventByIdQuery(DraftId), CancellationToken.None);

        Assert.Equal(EventStatus.Draft, result.Status);
    }

    [Fact]
    public async Task A_draft_is_answered_to_an_admin()
    {
        await using var context = Arrange();

        var result = await ById(context, EventWorld.AdminId, UserRole.Admin)
            .Handle(new GetEventByIdQuery(DraftId), CancellationToken.None);

        Assert.Equal(EventStatus.Draft, result.Status);
    }

    [Fact]
    public async Task A_cancelled_event_is_not_found_by_a_participant_without_a_ticket()
    {
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            ById(context, EventWorld.ParticipantId, UserRole.Participant)
                .Handle(new GetEventByIdQuery(CancelledId), CancellationToken.None));
    }

    [Fact]
    public async Task A_cancelled_event_is_answered_to_a_participant_who_holds_a_ticket()
    {
        await using var context = Arrange();
        GiveSeat(context, CancelledId, EventWorld.ParticipantId, TicketStatus.Active);

        var result = await ById(context, EventWorld.ParticipantId, UserRole.Participant)
            .Handle(new GetEventByIdQuery(CancelledId), CancellationToken.None);

        Assert.Equal(EventStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task A_cancelled_ticket_does_not_keep_the_event_visible()
    {
        await using var context = Arrange();
        GiveSeat(context, CancelledId, EventWorld.ParticipantId, TicketStatus.Cancelled);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            ById(context, EventWorld.ParticipantId, UserRole.Participant)
                .Handle(new GetEventByIdQuery(CancelledId), CancellationToken.None));
    }

    [Fact]
    public async Task A_cancelled_event_is_answered_to_its_own_organizer()
    {
        await using var context = Arrange();

        var result = await ById(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetEventByIdQuery(CancelledId), CancellationToken.None);

        Assert.Equal(EventStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task A_cancelled_event_is_answered_to_an_admin()
    {
        await using var context = Arrange();

        var result = await ById(context, EventWorld.AdminId, UserRole.Admin)
            .Handle(new GetEventByIdQuery(CancelledId), CancellationToken.None);

        Assert.Equal(EventStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task A_cancelled_event_is_not_found_by_an_anonymous_caller()
    {
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Anonymously(context).Handle(new GetEventByIdQuery(CancelledId), CancellationToken.None));
    }

    [Fact]
    public async Task An_unknown_id_is_not_found()
    {
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            ById(context, EventWorld.AdminId, UserRole.Admin)
                .Handle(new GetEventByIdQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    // --- the same one, with nobody signed in --------------------------------------------
    //
    // The reads are open to anonymous callers, so every one of these paths now runs with no
    // token at all. What matters is that an anonymous caller is refused in exactly the way a
    // signed-in stranger is: reading RequireUserId() here would throw, the exception handler
    // would turn that into a 401, and a draft id answering 401 while an unknown id answered
    // 404 would confirm the draft exists.

    [Fact]
    public async Task A_draft_is_refused_to_an_anonymous_caller_the_same_way_as_to_a_stranger()
    {
        await using var context = Arrange();

        var anonymous = await Assert.ThrowsAsync<NotFoundException>(() =>
            Anonymously(context).Handle(new GetEventByIdQuery(DraftId), CancellationToken.None));

        var signedIn = await Assert.ThrowsAsync<NotFoundException>(() =>
            ById(context, EventWorld.ParticipantId, UserRole.Participant)
                .Handle(new GetEventByIdQuery(DraftId), CancellationToken.None));

        // Same type and same message, so the two answer with the same status and the same
        // body. Anything that told them apart would be the tell.
        Assert.Equal(signedIn.GetType(), anonymous.GetType());
        Assert.Equal(signedIn.Message, anonymous.Message);
    }

    [Fact]
    public async Task A_submitted_event_is_refused_to_an_anonymous_caller_too()
    {
        // Rule 1 hides two statuses, not one. Testing only Draft would leave an event waiting
        // for approval readable by the whole internet through the same door.
        var submittedId = Guid.CreateVersion7();
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(
            id: submittedId,
            title: "Waiting on an Admin",
            status: EventStatus.PendingApproval,
            startHour: 8,
            endHour: 9));

        var anonymous = await Assert.ThrowsAsync<NotFoundException>(() =>
            Anonymously(context).Handle(new GetEventByIdQuery(submittedId), CancellationToken.None));

        var signedIn = await Assert.ThrowsAsync<NotFoundException>(() =>
            ById(context, EventWorld.ParticipantId, UserRole.Participant)
                .Handle(new GetEventByIdQuery(submittedId), CancellationToken.None));

        Assert.Equal(signedIn.Message, anonymous.Message);
    }

    [Fact]
    public async Task An_unknown_id_is_not_found_by_an_anonymous_caller_either()
    {
        // The other half of the pair: with a draft and an unknown id both answering the same
        // way, an anonymous caller cannot tell the two apart, which is the whole point.
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Anonymously(context)
                .Handle(new GetEventByIdQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    [Fact]
    public async Task A_published_event_is_answered_in_full_to_an_anonymous_caller()
    {
        await using var context = Arrange();

        var result = await Anonymously(context)
            .Handle(new GetEventByIdQuery(PublishedId), CancellationToken.None);

        // The whole detail, not a thinner anonymous shape - the screen is the same screen.
        Assert.Equal("Istanbul Angular Summit", result.Title);
        Assert.Equal("Main Auditorium", result.VenueName);
        Assert.Equal(250, result.VenueCapacity);
        Assert.Equal(EventStatus.Published, result.Status);
    }

    // --- the public list ----------------------------------------------------------------

    [Fact]
    public async Task The_public_list_never_contains_a_draft()
    {
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(), CancellationToken.None);

        Assert.DoesNotContain(result.Items, e => e.Status == EventStatus.Draft);
        Assert.Equal(2, result.TotalCount);
    }

    [Fact]
    public async Task The_public_list_shows_exactly_what_the_visibility_rule_allows()
    {
        // The handler cannot call EventRules.IsVisibleToParticipants - a predicate does not
        // translate to SQL - so it spells the same rule out in a Where. Two copies of one rule
        // drift, which is what happened to HoldsTheVenue and FindConflictAsync. This walks
        // every status and fails the moment the two disagree, whichever one moved.
        await using var context = EventWorld.Create();

        var statuses = Enum.GetValues<EventStatus>();

        context.Seed([.. statuses.Select((status, index) => EventWorld.NewEvent(
            title: $"Event in {status}",
            status: status,
            // Different rooms and hours: the venue rules are not what is under test here, and
            // several of these statuses hold their venue.
            venueId: index % 2 == 0 ? EventWorld.MainHallId : EventWorld.SmallRoomId,
            startHour: index,
            endHour: index + 1))]);

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(PageSize: 100), CancellationToken.None);

        var listed = result.Items.Select(e => e.Status).OrderBy(status => status).ToList();

        var allowed = statuses
            .Where(EventRules.IsVisibleToParticipants)
            .OrderBy(status => status)
            .ToList();

        Assert.Equal(allowed, listed);

        // Named rather than left to the comparison, because these three are the point of it.
        Assert.DoesNotContain(EventStatus.Draft, listed);
        Assert.DoesNotContain(EventStatus.PendingApproval, listed);
        Assert.DoesNotContain(EventStatus.Cancelled, listed);
    }

    [Fact]
    public async Task A_cancelled_event_is_not_listed()
    {
        // A called-off event is off the board, not kept around with a Cancelled badge for
        // a participant to notice.
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(), CancellationToken.None);

        Assert.DoesNotContain(result.Items, e => e.Id == CancelledId);
        Assert.DoesNotContain(result.Items, e => e.Status == EventStatus.Cancelled);
    }

    [Fact]
    public async Task The_public_list_is_soonest_first()
    {
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(), CancellationToken.None);

        var starts = result.Items.Select(e => e.StartDate).ToList();
        Assert.Equal(starts.OrderBy(d => d), starts);
    }

    [Theory]
    [InlineData("istanbul")]
    [InlineData("ISTANBUL")]
    [InlineData("  Istanbul  ")]
    public async Task Search_matches_the_title_whatever_the_case(string term)
    {
        // ADR-0200. An uppercase term is the case that breaks on a tr-TR machine when the
        // term is folded with the ambient culture instead of the invariant one.
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(Search: term), CancellationToken.None);

        Assert.Equal("Istanbul Angular Summit", Assert.Single(result.Items).Title);
    }

    [Fact]
    public async Task Filters_by_category()
    {
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(CategoryId: EventWorld.MusicId), CancellationToken.None);

        Assert.Equal("Jazz Night", Assert.Single(result.Items).Title);
    }

    [Fact]
    public async Task Filters_by_venue()
    {
        // One venue's schedule, which is what the event form asks for to warn about a clash
        // while the organizer is still typing.
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(VenueId: EventWorld.SmallRoomId), CancellationToken.None);

        Assert.Equal("Jazz Night", Assert.Single(result.Items).Title);
    }

    [Fact]
    public async Task Filters_by_city()
    {
        // Both seeded venues are in Istanbul, so this only proves the filter is wired to the
        // venue rather than that it can tell two cities apart - the negative case below does
        // the actual discriminating.
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(City: "istanbul"), CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
    }

    [Fact]
    public async Task A_city_with_no_venue_is_an_empty_page_not_an_error()
    {
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(City: "Ankara"), CancellationToken.None);

        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task Filters_by_status()
    {
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(Status: EventStatus.Published), CancellationToken.None);

        Assert.All(result.Items, e => Assert.Equal(EventStatus.Published, e.Status));
        Assert.Equal(2, result.TotalCount);
    }

    [Fact]
    public async Task Filters_by_the_start_date_range()
    {
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock()).Handle(
            new GetPublicEventsQuery(
                StartingFrom: EventWorld.At(12),
                StartingBefore: EventWorld.At(20)),
            CancellationToken.None);

        Assert.All(result.Items, e =>
        {
            Assert.True(e.StartDate >= EventWorld.At(12));
            Assert.True(e.StartDate < EventWorld.At(20));
        });
        Assert.NotEmpty(result.Items);
    }

    [Fact]
    public async Task The_total_count_describes_the_whole_match_not_the_page()
    {
        await using var context = Arrange();

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(Page: 1, PageSize: 1), CancellationToken.None);

        Assert.Single(result.Items);
        Assert.Equal(2, result.TotalCount);
        Assert.True(result.HasNext);
    }

    // --- the organizer's own list -------------------------------------------------------

    [Fact]
    public async Task An_organizer_sees_their_own_events_drafts_included()
    {
        await using var context = Arrange();

        var result = await Mine(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerEventsQuery(), CancellationToken.None);

        Assert.Contains(result.Items, e => e.Id == DraftId);
        Assert.Contains(result.Items, e => e.Id == CancelledId);
        Assert.DoesNotContain(result.Items, e => e.Id == OtherOrganizersId);
    }

    [Fact]
    public async Task An_organizer_never_sees_somebody_elses_event()
    {
        await using var context = Arrange();

        var result = await Mine(context, EventWorld.OtherOrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerEventsQuery(), CancellationToken.None);

        Assert.Equal(OtherOrganizersId, Assert.Single(result.Items).Id);
    }

    [Fact]
    public async Task An_admin_sees_every_event()
    {
        await using var context = Arrange();

        var result = await Mine(context, EventWorld.AdminId, UserRole.Admin)
            .Handle(new GetOrganizerEventsQuery(), CancellationToken.None);

        Assert.Equal(4, result.TotalCount);
        Assert.Contains(result.Items, e => e.Status == EventStatus.Cancelled);
    }

    [Fact]
    public async Task The_organizer_list_filters_by_status()
    {
        await using var context = Arrange();

        var result = await Mine(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerEventsQuery(Status: EventStatus.Draft), CancellationToken.None);

        Assert.Equal(DraftId, Assert.Single(result.Items).Id);
    }

    [Fact]
    public async Task The_organizer_list_can_filter_to_cancelled_events()
    {
        await using var context = Arrange();

        var result = await Mine(context, EventWorld.OrganizerId, UserRole.Organizer)
            .Handle(new GetOrganizerEventsQuery(Status: EventStatus.Cancelled), CancellationToken.None);

        Assert.Equal(CancelledId, Assert.Single(result.Items).Id);
    }

    // -----------------------------------------------------------------------------------

    // --- the photographs on both shapes ------------------------------------------------

    // The two URLs the seed hands every event. Deliberately different from each other: a
    // projection that reads the cover where the poster belongs then answers with the wrong
    // value rather than an equal one, and a test can see it.
    private const string SeededCover = "https://cdn.example.com/events/cover.jpg";
    private const string SeededPoster = "https://cdn.example.com/events/poster.jpg";

    [Fact]
    public async Task The_detail_shape_carries_both_photographs()
    {
        await using var context = Arrange();

        var result = await ById(context, EventWorld.ParticipantId, UserRole.Participant)
            .Handle(new GetEventByIdQuery(PublishedId), CancellationToken.None);

        Assert.Equal(SeededCover, result.CoverImageUrl);
        Assert.Equal(SeededPoster, result.PosterImageUrl);
    }

    [Fact]
    public async Task The_list_shape_carries_both_photographs()
    {
        await using var context = Arrange();

        var page = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(), CancellationToken.None);

        var listed = Assert.Single(page.Items, item => item.Id == PublishedId);
        Assert.Equal(SeededCover, listed.CoverImageUrl);
        Assert.Equal(SeededPoster, listed.PosterImageUrl);
    }

    /// <summary>
    /// A card needs the cover; the poster rides along because it is a scalar column and the
    /// page the card opens would otherwise read the row twice (ADR-0212). Pinned separately
    /// from the detail shape: #116 landed a decision on every surface that chose a category
    /// and none that read one, and this is the same pair of lists.
    /// </summary>
    [Fact]
    public async Task The_two_shapes_agree_on_which_photograph_is_which()
    {
        await using var context = Arrange();

        var detail = await ById(context, EventWorld.ParticipantId, UserRole.Participant)
            .Handle(new GetEventByIdQuery(PublishedId), CancellationToken.None);
        var page = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(), CancellationToken.None);
        var listed = Assert.Single(page.Items, item => item.Id == PublishedId);

        Assert.Equal(detail.CoverImageUrl, listed.CoverImageUrl);
        Assert.Equal(detail.PosterImageUrl, listed.PosterImageUrl);
        Assert.NotEqual(listed.CoverImageUrl, listed.PosterImageUrl);
    }

    private static GetEventByIdQueryHandler ById(
        ApplicationDbContext context, Guid userId, UserRole role) =>
        new(context, new FakeCurrentUser(userId, role));

    /// <summary>No token at all: no id and no role, the way an anonymous request arrives.</summary>
    private static GetEventByIdQueryHandler Anonymously(ApplicationDbContext context) =>
        new(context, new FakeCurrentUser(null, null));

    private static GetOrganizerEventsQueryHandler Mine(
        ApplicationDbContext context, Guid userId, UserRole role) =>
        new(context, new FakeCurrentUser(userId, role));

    private static void GiveSeat(
        ApplicationDbContext context, Guid eventId, Guid userId, TicketStatus status)
    {
        context.Tickets.Add(new Ticket
        {
            EventId = eventId,
            UserId = userId,
            TicketNumber = "EVT-TEST-1",
            QrToken = "qr-test-1",
            Status = status,
            CreatedDate = DateTimeOffset.UtcNow
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    /// <summary>
    /// Four events: a draft and two live ones from one organizer, and one from another.
    /// Different venues and hours, so the double-booking check is not what is being tested.
    /// </summary>
    private static ApplicationDbContext Arrange()
    {
        var context = EventWorld.Create();

        context.Seed(
            EventWorld.NewEvent(
                id: DraftId, title: "Unfinished Draft", startHour: 8, endHour: 9),
            EventWorld.NewEvent(
                id: PublishedId,
                title: "Istanbul Angular Summit",
                status: EventStatus.Published,
                startHour: 10,
                endHour: 12),
            EventWorld.NewEvent(
                id: CancelledId,
                title: "Called Off",
                status: EventStatus.Cancelled,
                startHour: 13,
                endHour: 15),
            EventWorld.NewEvent(
                id: OtherOrganizersId,
                organizerId: EventWorld.OtherOrganizerId,
                categoryId: EventWorld.MusicId,
                venueId: EventWorld.SmallRoomId,
                title: "Jazz Night",
                capacity: 40,
                status: EventStatus.Published,
                startHour: 16,
                endHour: 18));

        return context;
    }

    [Fact]
    public async Task Filters_to_events_at_or_above_a_minimum_price()
    {
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "Free", status: EventStatus.Published, price: 0m, startHour: 9, endHour: 10),
            EventWorld.NewEvent(title: "Cheap", status: EventStatus.Published, price: 50m, startHour: 11, endHour: 12),
            EventWorld.NewEvent(title: "Dear", status: EventStatus.Published, price: 500m, startHour: 13, endHour: 14));

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(MinPrice: 50m, PageSize: 100), CancellationToken.None);

        Assert.Equal(["Cheap", "Dear"], result.Items.Select(e => e.Title).Order());
    }

    [Fact]
    public async Task Both_ends_are_inclusive()
    {
        // A range that excluded its own bounds would drop the event somebody typed the number
        // of, which is the one they were most likely looking for.
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "Exactly fifty", status: EventStatus.Published, price: 50m, startHour: 9, endHour: 10),
            EventWorld.NewEvent(title: "Exactly two hundred", status: EventStatus.Published, price: 200m, startHour: 11, endHour: 12));

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(MinPrice: 50m, MaxPrice: 200m, PageSize: 100), CancellationToken.None);

        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public async Task A_maximum_of_zero_is_how_somebody_asks_for_free_events()
    {
        // The case the filter exists for, and it works only because free is a price of zero
        // rather than a separate flag (ADR-0020 §3). A `free=true` parameter would have been
        // a second way to say the same thing, and the two would eventually disagree.
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "Free", status: EventStatus.Published, price: 0m, startHour: 9, endHour: 10),
            EventWorld.NewEvent(title: "A lira", status: EventStatus.Published, price: 1m, startHour: 11, endHour: 12));

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(MaxPrice: 0m, PageSize: 100), CancellationToken.None);

        Assert.Equal(["Free"], result.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task Price_bounds_do_not_disturb_the_draft_filter()
    {
        // Every filter on this endpoint composes with rule 1 rather than replacing it. A price
        // bound that widened the result to drafts would be the worst kind of regression here.
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "Draft one", status: EventStatus.Draft, price: 10m, startHour: 9, endHour: 10),
            EventWorld.NewEvent(title: "Published one", status: EventStatus.Published, price: 10m, startHour: 11, endHour: 12));

        var result = await new GetPublicEventsQueryHandler(context, new FakeClock())
            .Handle(new GetPublicEventsQuery(MinPrice: 0m, PageSize: 100), CancellationToken.None);

        Assert.Equal(["Published one"], result.Items.Select(e => e.Title));
    }

    // --- past and upcoming (ADR-0020 §7) -------------------------------------------------

    /// <summary>Noon on the day these events are scheduled, so morning is past and evening is not.</summary>
    private static FakeClock Noon() => new(EventWorld.At(12));

    private static ApplicationDbContext ATimelineAroundNoon()
    {
        var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "Breakfast talk", status: EventStatus.Published, startHour: 8, endHour: 9),
            EventWorld.NewEvent(title: "Ends exactly at noon", status: EventStatus.Published, startHour: 10, endHour: 12),
            EventWorld.NewEvent(title: "Running over noon", status: EventStatus.Published, startHour: 11, endHour: 14),
            EventWorld.NewEvent(title: "Evening concert", status: EventStatus.Published, startHour: 18, endHour: 20));

        return context;
    }

    [Fact]
    public async Task Upcoming_leaves_out_what_has_already_finished()
    {
        await using var context = ATimelineAroundNoon();

        var result = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Upcoming, PageSize: 100),
            CancellationToken.None);

        Assert.Equal(["Evening concert", "Running over noon"], result.Items.Select(e => e.Title).Order());
    }

    [Fact]
    public async Task Past_is_everything_that_has_finished()
    {
        await using var context = ATimelineAroundNoon();

        var result = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Past, PageSize: 100),
            CancellationToken.None);

        Assert.Equal(["Breakfast talk", "Ends exactly at noon"], result.Items.Select(e => e.Title).Order());
    }

    [Fact]
    public async Task An_event_that_ends_at_this_very_instant_is_past()
    {
        // The boundary, stated rather than left to whichever way the comparison happened to
        // fall. It is half-open, the same convention as venue occupancy (ADR-0202): an event
        // owns [StartDate, EndDate), so the moment EndDate arrives it is over - which is
        // exactly why a talk may start at noon in a room a workshop vacated at noon.
        //
        // Flip it and the two sides of this endpoint disagree with the booking rule about
        // what "12:00" means.
        await using var context = ATimelineAroundNoon();

        var past = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Past, PageSize: 100),
            CancellationToken.None);

        var upcoming = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Upcoming, PageSize: 100),
            CancellationToken.None);

        Assert.Contains(past.Items, e => e.Title == "Ends exactly at noon");
        Assert.DoesNotContain(upcoming.Items, e => e.Title == "Ends exactly at noon");
    }

    [Fact]
    public async Task An_event_running_right_now_is_upcoming_rather_than_past()
    {
        // "Upcoming" reads like "has not started", and it deliberately does not mean that.
        // An event happening around you has not finished, and dropping it from both sides
        // would leave a row belonging to neither list.
        await using var context = ATimelineAroundNoon();

        var result = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Upcoming, PageSize: 100),
            CancellationToken.None);

        Assert.Contains(result.Items, e => e.Title == "Running over noon");
    }

    [Fact]
    public async Task The_two_sides_together_are_the_unfiltered_list()
    {
        // Exhaustive and disjoint. Written with the same comparison on both sides, an event
        // would fall into both lists or into neither, and this is the test that notices.
        await using var context = ATimelineAroundNoon();

        var all = await new GetPublicEventsQueryHandler(context, Noon())
            .Handle(new GetPublicEventsQuery(PageSize: 100), CancellationToken.None);

        var past = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Past, PageSize: 100),
            CancellationToken.None);

        var upcoming = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Upcoming, PageSize: 100),
            CancellationToken.None);

        Assert.Equal(4, all.TotalCount);
        Assert.Equal(all.TotalCount, past.TotalCount + upcoming.TotalCount);
        Assert.Empty(past.Items.Select(e => e.Id).Intersect(upcoming.Items.Select(e => e.Id)));
    }

    [Fact]
    public async Task Leaving_the_timeframe_out_lists_both_sides()
    {
        // The behaviour that was here before the parameter existed.
        await using var context = ATimelineAroundNoon();

        var result = await new GetPublicEventsQueryHandler(context, Noon())
            .Handle(new GetPublicEventsQuery(PageSize: 100), CancellationToken.None);

        Assert.Equal(4, result.TotalCount);
    }

    [Fact]
    public async Task The_split_follows_the_end_date_and_not_the_status()
    {
        // ADR-0020 §7, and the reason this is not just status=Completed. Completed is set by
        // a transition that can lag, so an event that ended this morning is past while still
        // reading Published - and a cancelled evening event has not happened yet.
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "Finished but still Published", status: EventStatus.Published, startHour: 8, endHour: 9),
            EventWorld.NewEvent(title: "Cancelled but still to come", status: EventStatus.Cancelled, startHour: 18, endHour: 20));

        var past = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Past, PageSize: 100),
            CancellationToken.None);

        Assert.Equal(["Finished but still Published"], past.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task The_timeframe_and_the_status_filter_narrow_together()
    {
        // Two independent questions, so they AND. Asking for completed events that are still
        // to come is a reasonable thing to want, and neither filter may swallow the other.
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "Completed and over", status: EventStatus.Completed, startHour: 8, endHour: 9),
            EventWorld.NewEvent(title: "Completed and to come", status: EventStatus.Completed, startHour: 18, endHour: 20),
            EventWorld.NewEvent(title: "Published and to come", status: EventStatus.Published, startHour: 15, endHour: 16));

        var result = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(
                Status: EventStatus.Completed,
                Timeframe: EventTimeframe.Upcoming,
                PageSize: 100),
            CancellationToken.None);

        Assert.Equal(["Completed and to come"], result.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task The_timeframe_filter_does_not_disturb_the_draft_filter()
    {
        // Rule 1 again. A draft that finished yesterday is still nobody's business.
        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(title: "Draft and over", status: EventStatus.Draft, startHour: 8, endHour: 9),
            EventWorld.NewEvent(title: "Published and over", status: EventStatus.Published, startHour: 10, endHour: 11));

        var result = await new GetPublicEventsQueryHandler(context, Noon()).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Past, PageSize: 100),
            CancellationToken.None);

        Assert.Equal(["Published and over"], result.Items.Select(e => e.Title));
    }

    [Fact]
    public async Task The_listed_events_are_exactly_what_the_end_date_rule_says()
    {
        // The handler cannot call EventRules.HasEnded - a predicate does not translate to SQL
        // - so it spells the same comparison out in a Where. The same drift risk, and the
        // same kind of pin, as the visibility test above: this walks every hour of the day
        // and fails the moment the rule and the query disagree about any of them, whichever
        // one moved. The boundary hour is in the set on purpose.
        await using var context = EventWorld.Create();

        var hours = Enumerable.Range(1, 20).ToList();

        context.Seed([.. hours.Select(hour => EventWorld.NewEvent(
            title: $"Ends at {hour}",
            status: EventStatus.Published,
            // Different rooms: the venue rules are not what is under test here.
            venueId: hour % 2 == 0 ? EventWorld.MainHallId : EventWorld.SmallRoomId,
            startHour: 0,
            endHour: hour))]);

        var clock = Noon();

        var past = await new GetPublicEventsQueryHandler(context, clock).Handle(
            new GetPublicEventsQuery(Timeframe: EventTimeframe.Past, PageSize: 100),
            CancellationToken.None);

        var expected = hours
            .Where(hour => EventRules.HasEnded(EventWorld.At(hour), clock.UtcNow))
            .Select(hour => $"Ends at {hour}")
            .Order()
            .ToList();

        Assert.Equal(expected, past.Items.Select(e => e.Title).Order());
        Assert.NotEmpty(expected);
    }

    // --- the timeframe a caller may ask for ----------------------------------------------

    [Theory]
    [InlineData(EventTimeframe.Upcoming)]
    [InlineData(EventTimeframe.Past)]
    public void Either_timeframe_is_accepted(EventTimeframe timeframe)
    {
        var result = new GetPublicEventsQueryValidator()
            .Validate(new GetPublicEventsQuery(Timeframe: timeframe));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void No_timeframe_at_all_is_accepted()
    {
        var result = new GetPublicEventsQueryValidator().Validate(new GetPublicEventsQuery());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void A_timeframe_outside_the_enum_is_refused()
    {
        // Both timeframe=99 and timeframe=Yesterday are already refused with 400 by the
        // scalar enum binder, checked against the running API rather than assumed - so this
        // rule guards the in-process caller, who can hand over a cast nobody checked. The
        // cast below is how that caller arrives, and it is the only way to reach the rule.
        var result = new GetPublicEventsQueryValidator()
            .Validate(new GetPublicEventsQuery(Timeframe: (EventTimeframe)99));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(GetPublicEventsQuery.Timeframe));
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.PendingApproval)]
    [InlineData(EventStatus.Cancelled)]
    public void A_status_the_catalogue_hides_is_refused_as_a_filter(EventStatus status)
    {
        var result = new GetPublicEventsQueryValidator()
            .Validate(new GetPublicEventsQuery(Status: status));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error =>
            error.PropertyName == nameof(GetPublicEventsQuery.Status));
    }
}
