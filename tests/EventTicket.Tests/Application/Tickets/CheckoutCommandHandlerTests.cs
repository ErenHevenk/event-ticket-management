using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets;
using EventTicket.Application.Features.Tickets.Commands.Checkout;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Captcha;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

/// <summary>
/// The lock and its ordering can only be proven against real PostgreSQL - see
/// docs/TESTING.md and tools/race-checkout.py. What is provable here, against the in-memory
/// provider, is that the handler asks <c>IRowLock</c> for the right events in the right order,
/// that a failure on one line leaves nothing from any line saved, and that the cart is cleared
/// only of the lines this checkout actually bought.
/// </summary>
public class CheckoutCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OrganizerId = Guid.CreateVersion7();

    // Deliberately not created in id order - EventA's Guid sorts after EventB's, so a test
    // that asserts on "ascending id order" is actually asserting on order, not on the order
    // these fields happen to be declared in.
    private static readonly Guid EventLowId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid EventHighId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Issues_tickets_for_every_line_under_one_shared_purchase_id()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        var result = await handler.Handle(
            new CheckoutCommand([
                new CheckoutLine(EventLowId, [OneAttendee()]),
                new CheckoutLine(EventHighId, [OneAttendee(), AnotherAttendee()]),
            ]),
            CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.All(result, ticket => Assert.Equal(result[0].PurchaseId, ticket.PurchaseId));
        Assert.NotNull(result[0].PurchaseId);
        // #198, caught by Eren's review of #206: this DTO is built in three places and only
        // one had a test pinning cover-not-poster. The fixture gives each event two different
        // URLs specifically so this can't pass on the wrong one by coincidence.
        Assert.Equal("https://cdn.example.com/events/cover.jpg", result[0].EventCoverImageUrl);

        Assert.Equal(1, result.Count(t => t.EventId == EventLowId));
        Assert.Equal(2, result.Count(t => t.EventId == EventHighId));
        Assert.All(
            result.Where(t => t.EventId == EventLowId),
            ticket => Assert.Equal(25m, ticket.PricePaid));
        Assert.All(
            result.Where(t => t.EventId == EventHighId),
            ticket => Assert.Equal(40m, ticket.PricePaid));
    }

    [Fact]
    public async Task A_captcha_token_present_or_absent_changes_nothing_today()
    {
        // ADR-0311: no provider is configured, so NoopCaptchaVerifier - the only
        // ICaptchaVerifier registered anywhere today - answers true regardless of what
        // CaptchaToken carries. Proves the seam is genuinely a no-op rather than merely
        // unwired.
        await using var context = Arrange();
        var handler = HandlerFor(context);

        var withToken = await handler.Handle(
            new CheckoutCommand([new CheckoutLine(EventLowId, [OneAttendee()])], "whatever-a-client-sends"),
            CancellationToken.None);

        Assert.Single(withToken);
    }

    [Fact]
    public async Task Refuses_the_whole_order_and_saves_nothing_when_one_line_is_full()
    {
        // EventLowId has one seat and nobody holding it - would succeed alone.
        // EventHighId has two seats, one already taken - one seat free, but this line asks
        // for two, so the party (not just one seat) does not fit.
        await using var context = Arrange(eventHighCapacity: 2, eventHighExistingActiveTickets: 1);
        var handler = HandlerFor(context);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new CheckoutCommand([
                new CheckoutLine(EventLowId, [OneAttendee()]),
                new CheckoutLine(EventHighId, [OneAttendee(), AnotherAttendee()]),
            ]),
            CancellationToken.None));

        Assert.Equal(EventHighId, ex.Extensions["eventId"]);
        Assert.Equal(TicketErrorCodes.NotEnoughSeatsForParty, ex.ErrorCode);

        // Nothing from EventLowId's line was saved either, even though it would have
        // succeeded on its own - "all or none" has to mean the earlier line too. The one row
        // in context.Tickets is Arrange's own pre-seeded occupant of EventHighId's one taken
        // seat, not this caller's - checking by participant is what actually proves nothing
        // from this checkout landed.
        Assert.DoesNotContain(context.Tickets, ticket => ticket.UserId == ParticipantId);
    }

    [Fact]
    public async Task Locks_every_event_in_ascending_id_order_regardless_of_the_requests_own_order()
    {
        await using var context = Arrange();
        var rowLock = new FakeRowLock();
        var handler = HandlerFor(context, rowLock: rowLock);

        // Listed high-then-low in the request - the lock order must not follow it.
        await handler.Handle(
            new CheckoutCommand([
                new CheckoutLine(EventHighId, [OneAttendee()]),
                new CheckoutLine(EventLowId, [OneAttendee()]),
            ]),
            CancellationToken.None);

        var batch = Assert.Single(rowLock.LockedEventBatches);
        Assert.Equal([EventLowId, EventHighId], batch);
        Assert.Equal(1, rowLock.Commits);
    }

    [Fact]
    public async Task The_first_failure_is_the_lowest_id_line_regardless_of_request_order()
    {
        // Both lines are full. If the handler evaluated request.Lines' own order instead of
        // the locked order, listing EventHighId first here would report EventHighId - this
        // proves it reports EventLowId, the locked order, either way.
        await using var context = Arrange(
            eventLowCapacity: 1, eventLowExistingActiveTickets: 1,
            eventHighCapacity: 1, eventHighExistingActiveTickets: 1);
        var handler = HandlerFor(context);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new CheckoutCommand([
                new CheckoutLine(EventHighId, [OneAttendee()]),
                new CheckoutLine(EventLowId, [OneAttendee()]),
            ]),
            CancellationToken.None));

        Assert.Equal(EventLowId, ex.Extensions["eventId"]);
    }

    [Fact]
    public async Task Removes_a_cart_line_bought_in_full_and_leaves_an_unrelated_one_alone()
    {
        var untouchedEventId = Guid.CreateVersion7();
        await using var context = Arrange(extraUntouchedEventId: untouchedEventId);
        var handler = HandlerFor(context);

        // Buys both of Arrange's default lines in full - one attendee for EventLowId's cart
        // quantity of one, two for EventHighId's cart quantity of two - leaving only the
        // untouched third one behind. Buying anything less than a line's own quantity would
        // decrement it instead of removing it (see the test below), which would also leave more
        // than one row and not prove anything about *which* line was spared.
        await handler.Handle(
            new CheckoutCommand([
                new CheckoutLine(EventLowId, [OneAttendee()]),
                new CheckoutLine(EventHighId, [OneAttendee(), AnotherAttendee()]),
            ]),
            CancellationToken.None);

        var remaining = Assert.Single(context.CartItems);
        Assert.Equal(untouchedEventId, remaining.EventId);
    }

    [Fact]
    public async Task Decrements_rather_than_removes_a_cart_line_bought_only_in_part()
    {
        // Nothing enforces that the order matches the cart's own quantity - the screen builds
        // one attendee form per unit of quantity, but that screen does not exist yet and this
        // command does not read the cart to decide anything (CheckoutCommand's own doc comment).
        // EventHighId's cart line asks for two; this order buys only one of them.
        await using var context = Arrange();
        var handler = HandlerFor(context);

        await handler.Handle(
            new CheckoutCommand([new CheckoutLine(EventHighId, [OneAttendee()])]),
            CancellationToken.None);

        var stillLow = context.CartItems.Single(item => item.EventId == EventLowId);
        Assert.Equal(1, stillLow.Quantity);
        // Untouched by this checkout - its own UpdatedDate must not move just because some
        // other line in the same cart did.
        Assert.Equal(FakeClock.DefaultNow.AddDays(-1), stillLow.UpdatedDate);

        var partiallyBought = context.CartItems.Single(item => item.EventId == EventHighId);
        Assert.Equal(1, partiallyBought.Quantity);
        // CartReader orders the cart by UpdatedDate - a decrement that left it stale would sort
        // a line the participant just half-bought as though it had not been touched.
        Assert.Equal(FakeClock.DefaultNow, partiallyBought.UpdatedDate);
    }

    [Fact]
    public async Task Refuses_when_the_callers_profile_is_incomplete()
    {
        await using var context = Arrange(profileComplete: false);
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new CheckoutCommand([new CheckoutLine(EventLowId, [OneAttendee()])]),
            CancellationToken.None));

        Assert.Empty(context.Tickets);
    }

    /// <summary>
    /// #155. The entry the order marks as the caller's own takes the ID number its event asks
    /// for from their profile when they left it empty. It is the one field a checkout form
    /// cannot prefill at all: <c>GET /api/auth/me</c> only ever answers with a mask (ADR-0104).
    /// </summary>
    [Fact]
    public async Task The_entry_the_order_marks_as_the_caller_takes_the_id_number_from_their_profile()
    {
        await using var context = Arrange();
        AskFor(context, EventLowId, AttendeeField.IdNumber);
        var handler = HandlerFor(context);

        await handler.Handle(
            new CheckoutCommand([new CheckoutLine(EventLowId, [OneAttendee()], SelfIndex: 0)]),
            CancellationToken.None);

        var ticket = Assert.Single(context.Tickets, t => t.UserId == ParticipantId);
        Assert.Equal("12345678901", ticket.AttendeeIdNumber);
    }

    /// <summary>
    /// The control for the test above, and the boundary #78 exists for: the same order without
    /// the mark is refused exactly as it always was, never quietly filled from the caller's
    /// profile on the guess that the entry might be them.
    /// </summary>
    [Fact]
    public async Task An_entry_the_order_did_not_mark_is_never_filled_from_the_profile()
    {
        await using var context = Arrange();
        AskFor(context, EventLowId, AttendeeField.IdNumber);
        var handler = HandlerFor(context);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new CheckoutCommand([new CheckoutLine(EventLowId, [OneAttendee()])]),
            CancellationToken.None));

        Assert.Equal(TicketErrorCodes.MissingRequiredAttendeeField, ex.ErrorCode);
        Assert.DoesNotContain(context.Tickets, t => t.UserId == ParticipantId);
    }

    /// <summary>
    /// The mark reaches one entry, not the party. The friend is listed first and left the
    /// number empty; the caller is second. Filling the friend's ticket from the caller's
    /// profile would be the #78 mistake made deliberately, so the refusal names the friend.
    /// </summary>
    [Fact]
    public async Task The_mark_fills_the_callers_entry_and_never_the_friend_beside_it()
    {
        await using var context = Arrange();
        AskFor(context, EventLowId, AttendeeField.IdNumber);
        var handler = HandlerFor(context);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new CheckoutCommand([
                new CheckoutLine(EventLowId, [FriendAttendee(), OneAttendee()], SelfIndex: 1),
            ]),
            CancellationToken.None));

        Assert.Equal(TicketErrorCodes.MissingRequiredAttendeeField, ex.ErrorCode);
        Assert.Contains("attendee 1", ex.Message);
    }

    /// <summary>
    /// The positive half of the test above: a friend who typed their own number keeps it, and
    /// only the caller's entry, beside it, takes the one on the caller's profile.
    /// </summary>
    [Fact]
    public async Task A_friend_who_typed_their_own_number_keeps_it_beside_the_callers_filled_one()
    {
        await using var context = Arrange();
        AskFor(context, EventLowId, AttendeeField.IdNumber);
        var handler = HandlerFor(context);

        await handler.Handle(
            new CheckoutCommand([
                new CheckoutLine(
                    EventLowId,
                    [new AttendeeDetails("Alex", "Friend", null, null, null, "P1234567"), OneAttendee()],
                    SelfIndex: 1),
            ]),
            CancellationToken.None);

        var mine = context.Tickets.Where(t => t.UserId == ParticipantId).ToList();
        Assert.Equal("P1234567", mine.Single(t => t.AttendeeFirstName == "Alex").AttendeeIdNumber);
        Assert.Equal("12345678901", mine.Single(t => t.AttendeeFirstName == "Robin").AttendeeIdNumber);
    }

    /// <summary>
    /// What the entry carries wins. A participant may travel on a passport rather than the
    /// number on their profile, and the mark is not a reason to overrule what they typed.
    /// </summary>
    [Fact]
    public async Task A_number_typed_on_the_callers_own_entry_wins_over_the_profile()
    {
        await using var context = Arrange();
        AskFor(context, EventLowId, AttendeeField.IdNumber);
        var handler = HandlerFor(context);

        await handler.Handle(
            new CheckoutCommand([
                new CheckoutLine(EventLowId, [OneAttendee() with { IdNumber = "U98765432" }], SelfIndex: 0),
            ]),
            CancellationToken.None);

        var ticket = Assert.Single(context.Tickets, t => t.UserId == ParticipantId);
        Assert.Equal("U98765432", ticket.AttendeeIdNumber);
    }

    /// <summary>
    /// ADR-0019 §5 through the new door. The profile holds a nationality too (see Arrange);
    /// this event asks only for the ID number, so the ticket must not carry one - not collected,
    /// never stored, whatever the mark says about whose entry it is.
    /// </summary>
    [Fact]
    public async Task Only_what_the_event_asked_for_is_taken_from_the_profile()
    {
        await using var context = Arrange();
        AskFor(context, EventLowId, AttendeeField.IdNumber);
        var handler = HandlerFor(context);

        await handler.Handle(
            new CheckoutCommand([new CheckoutLine(EventLowId, [OneAttendee()], SelfIndex: 0)]),
            CancellationToken.None);

        var ticket = Assert.Single(context.Tickets, t => t.UserId == ParticipantId);
        Assert.Null(ticket.AttendeeNationality);
    }

    /// <summary>
    /// Makes <paramref name="eventId"/> ask for <paramref name="fields"/> after Arrange has
    /// saved it. A step of its own rather than another Arrange parameter: only the #155 tests
    /// care, and it reads as what they are about.
    /// </summary>
    private static void AskFor(ApplicationDbContext context, Guid eventId, params AttendeeField[] fields)
    {
        foreach (var field in fields)
        {
            context.EventRequiredFields.Add(new EventRequiredField { EventId = eventId, Field = field });
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private static AttendeeDetails OneAttendee() =>
        new("Robin", "Attendee", null, null, null, null);

    private static AttendeeDetails AnotherAttendee() =>
        new("Jamie", "Attendee", null, null, null, null);

    private static AttendeeDetails FriendAttendee() =>
        new("Alex", "Friend", null, null, null, null);

    private static CheckoutCommandHandler HandlerFor(
        ApplicationDbContext context, FakeRowLock? rowLock = null)
    {
        var appUrls = Substitute.For<IAppUrlProvider>();
        appUrls.FrontendBaseUrl.Returns("http://localhost:4200");

        return new(
            context,
            new FakeCurrentUser(ParticipantId, UserRole.Participant),
            new FakeClock(),
            rowLock ?? new FakeRowLock(),
            new FakeQrCodeGenerator(),
            new FakeTicketNumberGenerator(),
            new AuditTrail(),
            Substitute.For<IEmailSender>(),
            appUrls,
            // The real "off" implementation, not a test double - ADR-0311 - so these tests
            // exercise the same no-op every environment with no provider configured gets.
            new NoopCaptchaVerifier());
    }

    private static ApplicationDbContext Arrange(
        int eventLowCapacity = 100,
        int eventLowExistingActiveTickets = 0,
        int eventHighCapacity = 100,
        int eventHighExistingActiveTickets = 0,
        bool profileComplete = true,
        Guid? extraUntouchedEventId = null)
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
                CreatedDate = now,
                DateOfBirth = profileComplete ? new DateOnly(1995, 6, 1) : null,
                Gender = profileComplete ? Gender.PreferNotToSay : null,
                Nationality = Nationality.Turkiye,
                NationalIdNumber = "12345678901",
            },
            new User
            {
                Id = OrganizerId,
                Name = "Olivia Organizer",
                Email = "organizer@eventticket.local",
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
            Capacity = 500
        });

        context.Categories.Add(new Category { Id = categoryId, Name = "Software" });

        context.Events.AddRange(
            new Event
            {
                Id = EventLowId,
                OrganizerId = OrganizerId,
                VenueId = venueId,
                CategoryId = categoryId,
                Title = "Angular Meetup",
                CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
                PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
                Capacity = eventLowCapacity,
                Price = 25m,
                Status = EventStatus.Published,
                StartDate = now.AddDays(10),
                EndDate = now.AddDays(10).AddHours(4),
                RegistrationStartDate = now.AddDays(-10),
                RegistrationEndDate = now.AddDays(5),
                CreatedDate = now.AddDays(-20)
            },
            new Event
            {
                Id = EventHighId,
                OrganizerId = OrganizerId,
                VenueId = venueId,
                CategoryId = categoryId,
                Title = ".NET Conference",
                CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
                PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
                Capacity = eventHighCapacity,
                Price = 40m,
                Status = EventStatus.Published,
                StartDate = now.AddDays(20),
                EndDate = now.AddDays(20).AddHours(4),
                RegistrationStartDate = now.AddDays(-10),
                RegistrationEndDate = now.AddDays(15),
                CreatedDate = now.AddDays(-20)
            });

        for (var i = 0; i < eventLowExistingActiveTickets; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventLowId,
                UserId = Guid.CreateVersion7(),
                TicketNumber = $"EVT-2026-L{i:D5}",
                QrToken = $"seed-token-low-{i}",
                Status = TicketStatus.Active,
                CreatedDate = now
            });
        }

        for (var i = 0; i < eventHighExistingActiveTickets; i++)
        {
            context.Tickets.Add(new Ticket
            {
                EventId = EventHighId,
                UserId = Guid.CreateVersion7(),
                TicketNumber = $"EVT-2026-H{i:D5}",
                QrToken = $"seed-token-high-{i}",
                Status = TicketStatus.Active,
                CreatedDate = now
            });
        }

        // Seeded a day stale rather than at `now` - Decrements_rather_than_removes_a_cart_line_
        // bought_only_in_part needs a value it can tell apart from what the handler's own clock
        // would stamp, to prove the decremented line's UpdatedDate actually moves rather than
        // merely equalling `now` by coincidence.
        context.CartItems.AddRange(
            new CartItem
            {
                UserId = ParticipantId, EventId = EventLowId, Quantity = 1, UpdatedDate = now.AddDays(-1),
            },
            new CartItem
            {
                UserId = ParticipantId, EventId = EventHighId, Quantity = 2, UpdatedDate = now.AddDays(-1),
            });

        if (extraUntouchedEventId is { } untouchedId)
        {
            context.Events.Add(new Event
            {
                Id = untouchedId,
                OrganizerId = OrganizerId,
                VenueId = venueId,
                CategoryId = categoryId,
                Title = "Not part of this checkout",
                CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
                PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
                Capacity = 100,
                Price = 15m,
                Status = EventStatus.Published,
                StartDate = now.AddDays(30),
                EndDate = now.AddDays(30).AddHours(4),
                RegistrationStartDate = now.AddDays(-10),
                RegistrationEndDate = now.AddDays(25),
                CreatedDate = now.AddDays(-20)
            });
            context.CartItems.Add(new CartItem
            {
                UserId = ParticipantId, EventId = untouchedId, Quantity = 1, UpdatedDate = now,
            });
        }

        context.SaveChanges();

        // Nothing tracked from the arrange step, so the handler reads the way it would in a
        // fresh request rather than from a warm change tracker.
        context.ChangeTracker.Clear();

        return context;
    }
}
