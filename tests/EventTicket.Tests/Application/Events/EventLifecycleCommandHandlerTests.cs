using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Events.Commands.ChangeEventStatus;
using EventTicket.Application.Features.Events.Commands.PublishEvent;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// Publishing is where an event stops being a sketch and takes a room, so it is where every
/// condition about the room is decided. The rest of the lifecycle is a status change and a
/// check that the change is one the lifecycle allows.
/// </summary>
public class EventLifecycleCommandHandlerTests
{
    private static readonly Guid EventId = Guid.CreateVersion7();

    // --- publishing ---------------------------------------------------------------------

    [Fact]
    public async Task Publishing_a_draft_makes_it_public()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var result = await Publisher(context).Handle(
            new PublishEventCommand(EventId), CancellationToken.None);

        Assert.Equal(EventStatus.Published, result.Status);
        Assert.Equal(EventStatus.Published, context.Events.Single().Status);
    }

    [Theory]
    [InlineData(EventStatus.Published)]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Completed)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Only_a_draft_can_be_published(EventStatus status)
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: status));

        await Assert.ThrowsAsync<ConflictException>(() => Publisher(context).Handle(
            new PublishEventCommand(EventId), CancellationToken.None));

        Assert.Equal(status, context.Events.Single().Status);
    }

    [Fact]
    public async Task Publishing_is_refused_when_the_event_outgrew_its_venue()
    {
        // Workshop Room B holds 40. A draft for 100 in it can exist; it cannot be published.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, venueId: EventWorld.SmallRoomId, capacity: 100));

        var error = await Assert.ThrowsAsync<ConflictException>(() => Publisher(context).Handle(
            new PublishEventCommand(EventId), CancellationToken.None));

        Assert.Contains("Workshop Room B", error.Message);
        Assert.Equal(EventStatus.Draft, context.Events.Single().Status);
    }

    [Fact]
    public async Task The_first_draft_to_publish_takes_the_room_and_the_second_is_refused()
    {
        // Two organizers sketched the same evening. Neither draft blocked the other, and
        // this is the moment that gets settled.
        var firstId = Guid.CreateVersion7();
        var secondId = Guid.CreateVersion7();

        await using var context = EventWorld.Create();
        context.Seed(
            EventWorld.NewEvent(id: firstId, title: "Jazz Night", startHour: 10, endHour: 14),
            EventWorld.NewEvent(
                id: secondId,
                organizerId: EventWorld.OtherOrganizerId,
                title: "Rock Night",
                startHour: 12,
                endHour: 16));

        await Publisher(context).Handle(new PublishEventCommand(firstId), CancellationToken.None);

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            Publisher(context, EventWorld.OtherOrganizerId).Handle(
                new PublishEventCommand(secondId), CancellationToken.None));

        Assert.Contains("Jazz Night", error.Message);
        Assert.Equal(EventStatus.Draft, context.Events.Single(e => e.Id == secondId).Status);
    }

    [Fact]
    public async Task An_organizer_cannot_publish_somebody_elses_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Publisher(context, EventWorld.OtherOrganizerId).Handle(
                new PublishEventCommand(EventId), CancellationToken.None));
    }

    [Fact]
    public async Task An_admin_can_publish_anybody_s_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var result = await Publisher(context, EventWorld.AdminId, UserRole.Admin).Handle(
            new PublishEventCommand(EventId), CancellationToken.None);

        Assert.Equal(EventStatus.Published, result.Status);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = EventWorld.Create();

        await Assert.ThrowsAsync<NotFoundException>(() => Publisher(context).Handle(
            new PublishEventCommand(Guid.CreateVersion7()), CancellationToken.None));
    }

    // --- the claim is serialized, not only checked ---------------------------------------

    [Fact]
    public async Task Publishing_takes_the_lock_on_the_room_it_is_claiming()
    {
        // The in-memory provider cannot show a race. What it can show is that the handler
        // asked for the lock and committed it - which is the part a refactor could quietly
        // drop, leaving the check-then-act gap ADR-0203 exists to close.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, venueId: EventWorld.MainHallId));

        var venueLock = new FakeVenueScheduleLock();

        await Publisher(context, venueLock: venueLock).Handle(
            new PublishEventCommand(EventId), CancellationToken.None);

        Assert.Equal(EventWorld.MainHallId, Assert.Single(venueLock.Acquired));
        Assert.Equal(1, venueLock.Commits);
    }

    [Fact]
    public async Task A_refused_publish_holds_the_lock_but_never_commits_it()
    {
        // Disposing without committing is what rolls the transaction back, so a refusal must
        // not commit. If it did, a partial write could survive a rejection.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, venueId: EventWorld.SmallRoomId, capacity: 100));

        var venueLock = new FakeVenueScheduleLock();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Publisher(context, venueLock: venueLock).Handle(
                new PublishEventCommand(EventId), CancellationToken.None));

        Assert.Single(venueLock.Acquired);
        Assert.Equal(0, venueLock.Commits);
    }

    [Fact]
    public async Task An_unknown_event_is_refused_before_any_lock_is_taken()
    {
        await using var context = EventWorld.Create();
        var venueLock = new FakeVenueScheduleLock();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Publisher(context, venueLock: venueLock).Handle(
                new PublishEventCommand(Guid.CreateVersion7()), CancellationToken.None));

        Assert.Empty(venueLock.Acquired);
    }

    // --- the rest of the lifecycle ------------------------------------------------------

    [Theory]
    [InlineData(EventStatus.Published, EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Published, EventStatus.Completed)]
    [InlineData(EventStatus.Published, EventStatus.Cancelled)]
    [InlineData(EventStatus.RegistrationClosed, EventStatus.Completed)]
    [InlineData(EventStatus.RegistrationClosed, EventStatus.Cancelled)]
    [InlineData(EventStatus.Draft, EventStatus.Cancelled)]
    public async Task Moves_the_event_along_the_lifecycle(EventStatus from, EventStatus to)
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: from));

        var result = await Changer(context).Handle(
            new ChangeEventStatusCommand(EventId, to), CancellationToken.None);

        Assert.Equal(to, result.Status);
    }

    [Theory]
    [InlineData(EventStatus.Completed, EventStatus.Cancelled)]
    [InlineData(EventStatus.Cancelled, EventStatus.Completed)]
    [InlineData(EventStatus.Draft, EventStatus.Completed)]
    [InlineData(EventStatus.Draft, EventStatus.RegistrationClosed)]
    public async Task Refuses_a_transition_the_lifecycle_does_not_allow(EventStatus from, EventStatus to)
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: from));

        await Assert.ThrowsAsync<ConflictException>(() => Changer(context).Handle(
            new ChangeEventStatusCommand(EventId, to), CancellationToken.None));

        Assert.Equal(from, context.Events.Single().Status);
    }

    [Fact]
    public async Task A_cancelled_event_frees_its_room_for_somebody_else()
    {
        // Cancelling is not only a label: it is what lets the room be booked again.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));

        await Changer(context).Handle(
            new ChangeEventStatusCommand(EventId, EventStatus.Cancelled), CancellationToken.None);

        var replacementId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(
            id: replacementId, organizerId: EventWorld.OtherOrganizerId, title: "Replacement"));

        var published = await Publisher(context, EventWorld.OtherOrganizerId).Handle(
            new PublishEventCommand(replacementId), CancellationToken.None);

        Assert.Equal(EventStatus.Published, published.Status);
    }

    [Fact]
    public async Task An_organizer_cannot_cancel_somebody_elses_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Changer(context, EventWorld.OtherOrganizerId).Handle(
                new ChangeEventStatusCommand(EventId, EventStatus.Cancelled), CancellationToken.None));
    }

    // -----------------------------------------------------------------------------------

    private static PublishEventCommandHandler Publisher(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Organizer,
        FakeVenueScheduleLock? venueLock = null) =>
        new(context,
            new FakeCurrentUser(userId ?? EventWorld.OrganizerId, role),
            venueLock ?? new FakeVenueScheduleLock());

    private static ChangeEventStatusCommandHandler Changer(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Organizer) =>
        new(context, new FakeCurrentUser(userId ?? EventWorld.OrganizerId, role));
}
