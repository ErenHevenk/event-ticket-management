using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Cart.Commands.AddToCart;
using EventTicket.Application.Features.Cart.Commands.RemoveFromCart;
using EventTicket.Application.Features.Cart.Commands.SetCartItemQuantity;
using EventTicket.Application.Features.Cart.Queries.GetMyCart;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;
using CartDto = EventTicket.Application.Features.Cart.Dtos.CartDto;

namespace EventTicket.Tests.Application.Cart;

public class CartCommandHandlerTests
{
    private static readonly Guid ParticipantId = Guid.CreateVersion7();
    private static readonly Guid OtherParticipantId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();
    private static readonly Guid SecondEventId = Guid.CreateVersion7();

    private const decimal EventPrice = 150.00m;
    private const decimal SecondEventPrice = 80.50m;

    [Fact]
    public async Task Adding_an_event_puts_one_line_in_the_cart()
    {
        await using var context = Arrange();

        var cart = await Add(context, EventId, 2);

        var line = Assert.Single(cart.Lines);
        Assert.Equal(EventId, line.EventId);
        Assert.Equal(2, line.Quantity);
        Assert.Equal(2, cart.TotalQuantity);
    }

    [Fact]
    public async Task Adding_the_same_event_again_increases_the_line_rather_than_adding_a_second()
    {
        await using var context = Arrange();

        await Add(context, EventId, 2);
        var cart = await Add(context, EventId, 3);

        var line = Assert.Single(cart.Lines);
        Assert.Equal(5, line.Quantity);
        Assert.Equal(5, cart.TotalQuantity);
    }

    [Fact]
    public async Task Total_quantity_counts_tickets_not_lines()
    {
        await using var context = Arrange();

        await Add(context, EventId, 2);
        var cart = await Add(context, SecondEventId, 3);

        Assert.Equal(2, cart.Lines.Count);
        Assert.Equal(5, cart.TotalQuantity);
    }

    /// <summary>
    /// The refusal is the point, not the clamp. A cart that quietly holds ten when eleven were
    /// asked for has told the participant something untrue about their own order, and they find
    /// out at the till rather than at the moment they typed it.
    /// </summary>
    [Fact]
    public async Task Going_over_the_line_maximum_is_refused_and_changes_nothing()
    {
        await using var context = Arrange();
        await Add(context, EventId, CartRules.MaxQuantityPerLine - 1);

        var refusal = await Assert.ThrowsAsync<ConflictException>(() => Add(context, EventId, 2));

        // The screen prints this one at a participant, so the reason has to be machine-readable
        // rather than an English sentence to match on (#191), and it carries what the line
        // already holds so the translated wording can say as much as the English one.
        //
        // Asserted as literals rather than through the constants, the way the waitlist and
        // checkout tests assert theirs: the value is the published contract, and a test written
        // against the constant passes whatever the constant is later changed to.
        Assert.Equal("CART_LINE_QUANTITY_EXCEEDED", refusal.ErrorCode);
        Assert.Equal(
            CartRules.MaxQuantityPerLine - 1,
            refusal.Extensions["cartLineQuantity"]);

        var cart = await Read(context);
        Assert.Equal(CartRules.MaxQuantityPerLine - 1, Assert.Single(cart.Lines).Quantity);
    }

    [Fact]
    public async Task Exactly_the_line_maximum_is_allowed()
    {
        await using var context = Arrange();
        await Add(context, EventId, CartRules.MaxQuantityPerLine - 1);

        var cart = await Add(context, EventId, 1);

        Assert.Equal(CartRules.MaxQuantityPerLine, Assert.Single(cart.Lines).Quantity);
    }

    [Fact]
    public async Task An_event_whose_registration_has_closed_cannot_be_added()
    {
        await using var context = Arrange(registrationEndDate: FakeClock.DefaultNow.AddDays(-1));

        var refusal = await Assert.ThrowsAsync<ConflictException>(() => Add(context, EventId, 1));

        // One refusal, one code, whichever door it comes through: registration, checkout, the
        // waitlist and now the cart all answer REGISTRATION_NOT_OPEN for this rule (#191).
        Assert.Equal("REGISTRATION_NOT_OPEN", refusal.ErrorCode);
        Assert.Equal(EventId, refusal.Extensions["eventId"]);
        Assert.Empty(context.CartItems);
    }

    [Fact]
    public async Task An_unpublished_event_cannot_be_added()
    {
        await using var context = Arrange(eventStatus: EventStatus.Draft);

        var refusal = await Assert.ThrowsAsync<ConflictException>(() => Add(context, EventId, 1));

        // Same code, and deliberately so: EventRules.IsRegistrationOpen refuses "not published"
        // and "outside the window" as one rule, and the message has always been one sentence
        // for both.
        Assert.Equal("REGISTRATION_NOT_OPEN", refusal.ErrorCode);
        Assert.Equal(EventId, refusal.Extensions["eventId"]);
        Assert.Empty(context.CartItems);
    }

    [Fact]
    public async Task An_unknown_event_is_reported_as_not_found()
    {
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() => Add(context, Guid.CreateVersion7(), 1));
    }

    [Fact]
    public async Task Setting_a_quantity_replaces_it_rather_than_adding_to_it()
    {
        await using var context = Arrange();
        await Add(context, EventId, 4);

        var cart = await Set(context, EventId, 2);

        Assert.Equal(2, Assert.Single(cart.Lines).Quantity);
    }

    /// <summary>
    /// Deliberate: a line whose window closed while it sat in the cart can still be reduced or
    /// removed. Refusing here would leave "start again" as the only way out of a stale line, and
    /// a participant who still wants two of the five would lose the other three as well.
    /// Whether the line can be *bought* is checkout's question, asked under the lock.
    /// </summary>
    [Fact]
    public async Task A_line_can_still_be_edited_after_its_registration_window_closes()
    {
        await using var context = Arrange();
        await Add(context, EventId, 4);
        CloseRegistration(context);

        var cart = await Set(context, EventId, 2);

        Assert.Equal(2, Assert.Single(cart.Lines).Quantity);
    }

    [Fact]
    public async Task A_line_can_still_be_removed_after_its_registration_window_closes()
    {
        await using var context = Arrange();
        await Add(context, EventId, 4);
        CloseRegistration(context);

        var cart = await Remove(context, EventId);

        Assert.Empty(cart.Lines);
    }

    [Fact]
    public async Task A_cancelled_event_drops_out_of_the_cart()
    {
        // The line sat there while the organizer called the event off. Keeping it with a
        // Cancelled badge is the same tombstone the event list used to keep.
        await using var context = Arrange();
        await Add(context, EventId, 2);
        await Add(context, SecondEventId, 1);
        CancelEvent(context, EventId);

        var cart = await Read(context);

        var remaining = Assert.Single(cart.Lines);
        Assert.Equal(SecondEventId, remaining.EventId);
        Assert.Equal(1, cart.TotalQuantity);
        Assert.Equal(SecondEventPrice, cart.TotalPrice);
    }

    [Fact]
    public async Task Setting_a_quantity_on_a_line_that_is_not_there_is_not_found()
    {
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() => Set(context, EventId, 2));
    }

    [Fact]
    public async Task Removing_a_line_that_is_not_there_is_not_found()
    {
        await using var context = Arrange();

        await Assert.ThrowsAsync<NotFoundException>(() => Remove(context, EventId));
    }

    [Fact]
    public async Task Removing_one_line_leaves_the_others()
    {
        await using var context = Arrange();
        await Add(context, EventId, 2);
        await Add(context, SecondEventId, 3);

        var cart = await Remove(context, EventId);

        Assert.Equal(SecondEventId, Assert.Single(cart.Lines).EventId);
        Assert.Equal(3, cart.TotalQuantity);
    }

    /// <summary>
    /// Every handler takes the user from <c>ICurrentUser</c> and never from the request, so
    /// there is no shape of call that reaches another person's cart. This is the test that
    /// would go red if one of them ever started trusting a user id off the wire.
    /// </summary>
    [Fact]
    public async Task A_cart_holds_only_its_own_owner_s_lines()
    {
        await using var context = Arrange();
        context.CartItems.Add(new CartItem
        {
            UserId = OtherParticipantId,
            EventId = EventId,
            Quantity = 7,
            UpdatedDate = FakeClock.DefaultNow
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var cart = await Add(context, SecondEventId, 1);

        Assert.Equal(SecondEventId, Assert.Single(cart.Lines).EventId);
        Assert.Equal(1, cart.TotalQuantity);
    }

    [Fact]
    public async Task The_most_recently_touched_line_comes_first()
    {
        await using var context = Arrange();
        await Add(context, EventId, 1);
        await Add(context, SecondEventId, 1);

        // Touching the older line moves it to the top, because a cart is ordered by what the
        // participant last did rather than by what they first added.
        var cart = await Set(context, EventId, 2, atMinutesFromNow: 5);

        Assert.Equal([EventId, SecondEventId], cart.Lines.Select(line => line.EventId));
    }

    [Fact]
    public async Task An_empty_cart_reads_as_empty_rather_than_failing()
    {
        await using var context = Arrange();

        var cart = await Read(context);

        Assert.Empty(cart.Lines);
        Assert.Equal(0, cart.TotalQuantity);
    }

    [Fact]
    public async Task A_line_reports_the_unit_price_and_what_the_line_comes_to()
    {
        await using var context = Arrange();

        var cart = await Add(context, EventId, 2);

        var line = Assert.Single(cart.Lines);
        Assert.Equal(EventPrice, line.UnitPrice);
        Assert.Equal(300.00m, line.LineTotal);
    }

    [Fact]
    public async Task The_cart_total_is_the_sum_of_the_line_totals()
    {
        await using var context = Arrange();

        await Add(context, EventId, 2);           // 2 x 150.00 = 300.00
        var cart = await Add(context, SecondEventId, 3);  // 3 x  80.50 = 241.50

        Assert.Equal(2, cart.Lines.Count);
        Assert.Equal(541.50m, cart.TotalPrice);
    }

    [Fact]
    public async Task Changing_a_quantity_multiplies_the_line_out_again()
    {
        await using var context = Arrange();
        await Add(context, EventId, 2);

        var cart = await Set(context, EventId, 4);

        var line = Assert.Single(cart.Lines);
        Assert.Equal(600.00m, line.LineTotal);
        Assert.Equal(600.00m, cart.TotalPrice);
    }

    [Fact]
    public async Task Removing_a_line_takes_its_money_out_of_the_total_too()
    {
        await using var context = Arrange();
        await Add(context, EventId, 2);
        await Add(context, SecondEventId, 3);

        var cart = await Remove(context, EventId);

        Assert.Equal(241.50m, cart.TotalPrice);
    }

    /// <summary>
    /// Free is a price of zero on the wire (ADR-0020 §3), not an absent field. The screen decides
    /// to print "Free" instead of a formatted zero; that is a rendering decision and this is the
    /// number it renders from.
    /// </summary>
    [Fact]
    public async Task A_free_event_costs_zero_rather_than_reporting_no_price_at_all()
    {
        await using var context = Arrange();
        SetEventPrice(context, EventId, 0m);

        var cart = await Add(context, EventId, 3);

        var line = Assert.Single(cart.Lines);
        Assert.Equal(0m, line.UnitPrice);
        Assert.Equal(0m, line.LineTotal);
        Assert.Equal(0m, cart.TotalPrice);
        Assert.Equal(3, cart.TotalQuantity);
    }

    /// <summary>
    /// The line quotes the price, it does not hold it. A cart line holds no seat (ADR-0020 §4)
    /// and for the same reason holds no price: snapshotting it here would let a cart keep
    /// yesterday's price open for as long as the participant left the tab there, which is a
    /// discount nobody granted. The number is fixed at checkout, onto the ticket's PricePaid.
    /// </summary>
    [Fact]
    public async Task A_line_quotes_the_price_now_rather_than_the_price_when_it_was_added()
    {
        await using var context = Arrange();
        await Add(context, EventId, 2);

        SetEventPrice(context, EventId, 200.00m);
        var cart = await Read(context);

        var line = Assert.Single(cart.Lines);
        Assert.Equal(200.00m, line.UnitPrice);
        Assert.Equal(400.00m, line.LineTotal);
        Assert.Equal(400.00m, cart.TotalPrice);
    }

    // -----------------------------------------------------------------------------------

    private static void SetEventPrice(ApplicationDbContext context, Guid eventId, decimal price)
    {
        var @event = context.Events.Single(e => e.Id == eventId);
        @event.Price = price;
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private static Task<CartDto> Add(
        ApplicationDbContext context, Guid eventId, int quantity) =>
        new AddToCartCommandHandler(context, Participant(), new FakeClock())
            .Handle(new AddToCartCommand(eventId, quantity), CancellationToken.None);

    private static Task<CartDto> Set(
        ApplicationDbContext context, Guid eventId, int quantity, int atMinutesFromNow = 0) =>
        new SetCartItemQuantityCommandHandler(
                context, Participant(), new FakeClock(FakeClock.DefaultNow.AddMinutes(atMinutesFromNow)))
            .Handle(new SetCartItemQuantityCommand(eventId, quantity), CancellationToken.None);

    private static Task<CartDto> Remove(
        ApplicationDbContext context, Guid eventId) =>
        new RemoveFromCartCommandHandler(context, Participant())
            .Handle(new RemoveFromCartCommand(eventId), CancellationToken.None);

    private static Task<CartDto> Read(ApplicationDbContext context) =>
        new GetMyCartQueryHandler(context, Participant())
            .Handle(new GetMyCartQuery(), CancellationToken.None);

    private static FakeCurrentUser Participant() => new(ParticipantId, UserRole.Participant);

    private static void CloseRegistration(ApplicationDbContext context)
    {
        var @event = context.Events.Single(e => e.Id == EventId);
        @event.RegistrationEndDate = FakeClock.DefaultNow.AddDays(-1);
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private static void CancelEvent(ApplicationDbContext context, Guid eventId)
    {
        var @event = context.Events.Single(e => e.Id == eventId);
        @event.Status = EventStatus.Cancelled;
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    /// <summary>
    /// The set is on the line because checkout builds a form per entry from the cart it just
    /// read, rather than fetching each event again (ADR-0508).
    ///
    /// Two lines, two different selections, in one assertion: a reader that answered with the
    /// caller's first event's fields for every line, or with the whole vocabulary, passes a
    /// one-line version of this test.
    ///
    /// <para>
    /// <b>The set, not the order, and that is not laziness.</b> The projection orders by
    /// <c>required.Field</c>, and the two providers do not agree on what that means: the
    /// in-memory provider compares the enum's numeric value, so it answers in vocabulary order,
    /// while Npgsql orders the <c>varchar(30)</c> the member is stored as, so it answers
    /// alphabetically. Verified against the running API rather than reasoned about -
    /// <c>GET /api/cart</c> returns <c>[DateOfBirth, FirstName, Gender, IdNumber, Nationality,
    /// Surname]</c> where this provider would return <c>[FirstName, Surname, DateOfBirth,
    /// Gender, Nationality, IdNumber]</c>. An ordered assertion here would pin the one the
    /// application never sees. <c>EventProjections</c> orders identically and so answers
    /// identically, which is what makes the contract's "same order as the event" true; and
    /// nothing reads this positionally - the screen asks whether a field is in the set.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Each_line_carries_its_own_events_attendee_fields()
    {
        await using var context = Arrange();
        await Add(context, EventId, 1);
        await Add(context, SecondEventId, 1);

        var cart = await Read(context);

        Assert.Equal(
            new HashSet<AttendeeField>
            {
                AttendeeField.FirstName, AttendeeField.Surname,
                AttendeeField.DateOfBirth, AttendeeField.IdNumber
            },
            cart.Lines.Single(line => line.EventId == EventId).RequiredAttendeeFields.ToHashSet());

        Assert.Equal(
            new HashSet<AttendeeField> { AttendeeField.FirstName, AttendeeField.Surname },
            cart.Lines.Single(line => line.EventId == SecondEventId).RequiredAttendeeFields.ToHashSet());
    }

    private static ApplicationDbContext Arrange(
        EventStatus eventStatus = EventStatus.Published,
        DateTimeOffset? registrationEndDate = null)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        var organizerId = Guid.CreateVersion7();
        var venueId = Guid.CreateVersion7();
        var categoryId = Guid.CreateVersion7();

        context.Users.AddRange(
            new User { Id = ParticipantId, Name = "Pat Participant", Email = "participant@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
            new User { Id = OtherParticipantId, Name = "Robin Participant", Email = "participant2@eventticket.local", PasswordHash = "hash", Role = UserRole.Participant, CreatedDate = now },
            new User { Id = organizerId, Name = "Olivia Organizer", Email = "organizer@eventticket.local", PasswordHash = "hash", Role = UserRole.Organizer, CreatedDate = now });

        context.Venues.Add(new Venue { Id = venueId, Name = "Main Auditorium", Address = "Somewhere", City = "Istanbul", Capacity = 500 });
        context.Categories.Add(new Category { Id = categoryId, Name = "Concert" });

        // Two different prices, neither a multiple of the other and neither a round number, so a
        // line total that has been multiplied by the wrong quantity - or a cart total that has
        // added the wrong lines - reads as an obviously wrong figure rather than a plausible one.
        foreach (var (id, title, price) in new[]
        {
            (EventId, "Autumn Live Session", EventPrice),
            (SecondEventId, "Winter Stand-up", SecondEventPrice),
        })
        {
            context.Events.Add(new Event
            {
                Id = id,
                OrganizerId = organizerId,
                VenueId = venueId,
                CategoryId = categoryId,
                Title = title,
                CoverImageUrl = "https://cdn.example.com/events/cover.jpg",
                PosterImageUrl = "https://cdn.example.com/events/poster.jpg",
                Price = price,
                Capacity = 100,
                Status = eventStatus,
                StartDate = now.AddDays(10),
                EndDate = now.AddDays(10).AddHours(4),
                RegistrationStartDate = now.AddDays(-10),
                RegistrationEndDate = registrationEndDate ?? now.AddDays(5),
                CreatedDate = now.AddDays(-20),
                // Two different selections on purpose. The checkout screen draws one field per
                // entry (#110), so a projection that answered with the wrong event's set - or
                // with every event's - would still look right against one seeded event.
                RequiredFields = [.. AttendeeFieldRules
                    .Normalize(id == EventId
                        ? [AttendeeField.DateOfBirth, AttendeeField.IdNumber]
                        : [])
                    .Select(field => new EventRequiredField { EventId = id, Field = field })]
            });
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
