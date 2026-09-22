using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Events.Commands.ChangeEventStatus;
using EventTicket.Application.Features.Events.Commands.SubmitForApproval;
using EventTicket.Domain.Entities;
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

    // --- submitting for approval ---------------------------------------------------------------------

    [Fact]
    public async Task Submitting_a_draft_sends_it_for_approval()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var result = await Publisher(context).Handle(
            new SubmitForApprovalCommand(EventId), CancellationToken.None);

        // Not Published. Nothing reaches the public without an Admin - ADR-0016.
        Assert.Equal(EventStatus.PendingApproval, result.Status);
        Assert.Equal(EventStatus.PendingApproval, context.Events.Single().Status);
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
            new SubmitForApprovalCommand(EventId), CancellationToken.None));

        Assert.Equal(status, context.Events.Single().Status);
    }

    [Fact]
    public async Task Publishing_is_refused_when_the_event_outgrew_its_venue()
    {
        // Workshop Room B holds 40. A draft for 100 in it can exist; it cannot be published.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, venueId: EventWorld.SmallRoomId, capacity: 100));

        var error = await Assert.ThrowsAsync<ConflictException>(() => Publisher(context).Handle(
            new SubmitForApprovalCommand(EventId), CancellationToken.None));

        Assert.Contains("Workshop Room B", error.Message);
        Assert.Equal(EventStatus.Draft, context.Events.Single().Status);
    }

    [Fact]
    public async Task The_first_draft_to_be_submitted_takes_the_room_and_the_second_is_refused()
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

        await Publisher(context).Handle(new SubmitForApprovalCommand(firstId), CancellationToken.None);

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            Publisher(context, EventWorld.OtherOrganizerId).Handle(
                new SubmitForApprovalCommand(secondId), CancellationToken.None));

        Assert.Contains("Jazz Night", error.Message);
        Assert.Equal(EventStatus.Draft, context.Events.Single(e => e.Id == secondId).Status);

        // Said out loud because it is the load-bearing half: the room is held by an event
        // that is still only *waiting* for an Admin, not by a published one. EventRules
        // .HoldsTheVenue is written as a negative, so PendingApproval holding the room is
        // what makes this refusal happen - see ADR-0206.
        Assert.Equal(
            EventStatus.PendingApproval, context.Events.Single(e => e.Id == firstId).Status);
    }

    [Fact]
    public async Task Resubmitting_clears_the_reason_it_came_back()
    {
        // The column explains the state the event is in now. A fresh submission is a fresh
        // request, and the history of the old one lives in the audit trail.
        await using var context = EventWorld.Create();
        var rejected = EventWorld.NewEvent(id: EventId);
        rejected.RejectionReason = "The room is too small for this.";
        context.Seed(rejected);

        var result = await Publisher(context).Handle(
            new SubmitForApprovalCommand(EventId), CancellationToken.None);

        Assert.Null(result.RejectionReason);
        Assert.Null(context.Events.Single().RejectionReason);
    }

    [Fact]
    public async Task A_submitted_event_can_be_cancelled_without_waiting_for_an_admin()
    {
        // Otherwise an event that has fallen through sits in the queue holding a room until
        // somebody gets round to rejecting it.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        var result = await Changer(context).Handle(
            new ChangeEventStatusCommand(EventId, EventStatus.Cancelled), CancellationToken.None);

        Assert.Equal(EventStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task An_organizer_cannot_submit_somebody_elses_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Publisher(context, EventWorld.OtherOrganizerId).Handle(
                new SubmitForApprovalCommand(EventId), CancellationToken.None));
    }

    [Fact]
    public async Task An_unapproved_organizer_cannot_submit_for_approval()
    {
        // A freshly self-registered organizer account (see RegisterOrganizerCommandHandler)
        // can draft, but the room-claiming step past it waits on an Admin approving the
        // account itself, not just the event.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var error = await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Publisher(context, isApproved: false).Handle(
                new SubmitForApprovalCommand(EventId), CancellationToken.None));

        Assert.Contains("pending admin approval", error.Message);
        Assert.Equal(EventStatus.Draft, context.Events.Single().Status);
    }

    [Fact]
    public async Task An_admin_is_never_gated_by_organizer_approval()
    {
        // The claim lives on the token, and an Admin's is never false in practice - this
        // pins that the gate checks the role first, not only the flag.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var result = await Publisher(
            context, EventWorld.AdminId, UserRole.Admin, isApproved: false).Handle(
                new SubmitForApprovalCommand(EventId), CancellationToken.None);

        Assert.Equal(EventStatus.PendingApproval, result.Status);
    }

    [Fact]
    public async Task An_admin_can_submit_anybody_s_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var result = await Publisher(context, EventWorld.AdminId, UserRole.Admin).Handle(
            new SubmitForApprovalCommand(EventId), CancellationToken.None);

        // An Admin submits like anybody else; approving it is a separate act (ADR-0016).
        Assert.Equal(EventStatus.PendingApproval, result.Status);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        await using var context = EventWorld.Create();

        await Assert.ThrowsAsync<NotFoundException>(() => Publisher(context).Handle(
            new SubmitForApprovalCommand(Guid.CreateVersion7()), CancellationToken.None));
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

        var venueLock = new FakeRowLock();

        await Publisher(context, venueLock: venueLock).Handle(
            new SubmitForApprovalCommand(EventId), CancellationToken.None);

        Assert.Equal(EventWorld.MainHallId, Assert.Single(venueLock.LockedVenues));
        Assert.Equal(1, venueLock.Commits);
    }

    [Fact]
    public async Task A_refused_publish_holds_the_lock_but_never_commits_it()
    {
        // Disposing without committing is what rolls the transaction back, so a refusal must
        // not commit. If it did, a partial write could survive a rejection.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, venueId: EventWorld.SmallRoomId, capacity: 100));

        var venueLock = new FakeRowLock();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Publisher(context, venueLock: venueLock).Handle(
                new SubmitForApprovalCommand(EventId), CancellationToken.None));

        Assert.Single(venueLock.LockedVenues);
        Assert.Equal(0, venueLock.Commits);
    }

    [Fact]
    public async Task An_unknown_event_is_refused_before_any_lock_is_taken()
    {
        await using var context = EventWorld.Create();
        var venueLock = new FakeRowLock();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Publisher(context, venueLock: venueLock).Handle(
                new SubmitForApprovalCommand(Guid.CreateVersion7()), CancellationToken.None));

        Assert.Empty(venueLock.LockedVenues);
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

        // Submitting is what claims the room now (ADR-0206), so this is where a room that
        // had not been freed would refuse.
        var replacement = await Publisher(context, EventWorld.OtherOrganizerId).Handle(
            new SubmitForApprovalCommand(replacementId), CancellationToken.None);

        Assert.Equal(EventStatus.PendingApproval, replacement.Status);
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

    // --- the trail -----------------------------------------------------------------------

    [Fact]
    public async Task Submitting_is_recorded()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var auditTrail = new AuditTrail();

        await Publisher(context, auditTrail: auditTrail)
            .Handle(new SubmitForApprovalCommand(EventId), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("EventSubmittedForApproval", recorded.Action);
        Assert.Equal(nameof(Event), recorded.EntityName);
        Assert.Equal(EventId, recorded.EntityId);
    }

    [Theory]
    [InlineData(EventStatus.Cancelled, "EventCancelled")]
    [InlineData(EventStatus.Completed, "EventCompleted")]
    [InlineData(EventStatus.RegistrationClosed, "EventRegistrationClosed")]
    public async Task Each_status_change_is_recorded_under_its_own_name(
        EventStatus target,
        string expectedAction)
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));

        var auditTrail = new AuditTrail();

        await Changer(context, auditTrail: auditTrail)
            .Handle(new ChangeEventStatusCommand(EventId, target), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal(expectedAction, recorded.Action);
        Assert.Equal(EventId, recorded.EntityId);
    }

    [Fact]
    public async Task A_refused_publish_records_nothing()
    {
        // ADR-0102 persists only what a handler that returned recorded, but a refusal should
        // not reach Record at all - a trail is a record of what happened, not of what was
        // attempted.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, venueId: EventWorld.SmallRoomId, capacity: 100));

        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Publisher(context, auditTrail: auditTrail)
                .Handle(new SubmitForApprovalCommand(EventId), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    [Fact]
    public async Task A_refused_transition_records_nothing()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Completed));

        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Changer(context, auditTrail: auditTrail).Handle(
                new ChangeEventStatusCommand(EventId, EventStatus.Cancelled), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    [Fact]
    public async Task Somebody_elses_event_records_nothing()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId));

        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Publisher(context, EventWorld.OtherOrganizerId, auditTrail: auditTrail)
                .Handle(new SubmitForApprovalCommand(EventId), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    // -----------------------------------------------------------------------------------

    private static SubmitForApprovalCommandHandler Publisher(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Organizer,
        FakeRowLock? venueLock = null,
        AuditTrail? auditTrail = null,
        bool isApproved = true) =>
        new(context,
            new FakeCurrentUser(userId ?? EventWorld.OrganizerId, role, isApproved),
            venueLock ?? new FakeRowLock(),
            auditTrail ?? new AuditTrail());

    private static ChangeEventStatusCommandHandler Changer(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Organizer,
        AuditTrail? auditTrail = null) =>
        new(context,
            new FakeCurrentUser(userId ?? EventWorld.OrganizerId, role),
            auditTrail ?? new AuditTrail());
}
