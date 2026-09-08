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

        await Assert.ThrowsAsync<ConflictException>(() => Add(context, EventId, 2));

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

        await Assert.ThrowsAsync<ConflictException>(() => Add(context, EventId, 1));

        Assert.Empty(context.CartItems);
    }

    [Fact]
    public async Task An_unpublished_event_cannot_be_added()
    {
        await using var context = Arrange(eventStatus: EventStatus.Draft);

        await Assert.ThrowsAsync<ConflictException>(() => Add(context, EventId, 1));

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

    // -----------------------------------------------------------------------------------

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

        foreach (var (id, title) in new[] { (EventId, "Autumn Live Session"), (SecondEventId, "Winter Stand-up") })
        {
            context.Events.Add(new Event
            {
                Id = id,
                OrganizerId = organizerId,
                VenueId = venueId,
                CategoryId = categoryId,
                Title = title,
                Capacity = 100,
                Status = eventStatus,
                StartDate = now.AddDays(10),
                EndDate = now.AddDays(10).AddHours(4),
                RegistrationStartDate = now.AddDays(-10),
                RegistrationEndDate = registrationEndDate ?? now.AddDays(5),
                CreatedDate = now.AddDays(-20)
            });
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
