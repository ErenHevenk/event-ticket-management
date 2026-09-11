using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Commands.ApproveEvent;
using EventTicket.Application.Features.Events.Commands.RejectEvent;
using EventTicket.Application.Features.Events.Commands.SubmitForApproval;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// An Admin deciding on a submission. Approving is the only way an event becomes public
/// (ADR-0016); sending it back is the only way it returns to Draft. Neither is Rule 11,
/// and neither takes a venue lock - the room was claimed at submit (ADR-0206).
/// </summary>
public class EventApprovalCommandHandlerTests
{
    private static readonly Guid EventId = Guid.CreateVersion7();
    private const string AReason = "The room is too small for this.";

    // --- approving ---------------------------------------------------------------------

    [Fact]
    public async Task An_admin_can_approve_anybody_s_pending_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        var result = await Approver(context).Handle(
            new ApproveEventCommand(EventId), CancellationToken.None);

        Assert.Equal(EventStatus.Published, result.Status);
        Assert.Equal(EventStatus.Published, context.Events.Single().Status);
        Assert.Null(result.RejectionReason);
    }

    [Fact]
    public async Task An_organizer_cannot_approve_even_their_own_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Approver(context, EventWorld.OrganizerId, UserRole.Organizer).Handle(
                new ApproveEventCommand(EventId), CancellationToken.None));

        Assert.Equal(EventStatus.PendingApproval, context.Events.Single().Status);
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Published)]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Completed)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Only_a_pending_event_can_be_approved(EventStatus status)
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: status));

        await Assert.ThrowsAsync<ConflictException>(() => Approver(context).Handle(
            new ApproveEventCommand(EventId), CancellationToken.None));

        Assert.Equal(status, context.Events.Single().Status);
    }

    [Fact]
    public async Task Approving_an_unknown_event_is_not_found()
    {
        await using var context = EventWorld.Create();

        await Assert.ThrowsAsync<NotFoundException>(() => Approver(context).Handle(
            new ApproveEventCommand(Guid.CreateVersion7()), CancellationToken.None));
    }

    [Fact]
    public async Task Approving_does_not_take_the_venue_lock()
    {
        // The room was claimed at submit. Taking the lock here would be a second claim,
        // and re-checking occupancy would refuse an Admin for a clash they cannot fix.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        var venueId = context.Events.Single().VenueId;

        await Approver(context).Handle(new ApproveEventCommand(EventId), CancellationToken.None);

        Assert.Equal(venueId, context.Events.Single().VenueId);
        Assert.Equal(EventStatus.Published, context.Events.Single().Status);
        Assert.True(EventRules.HoldsTheVenue(EventStatus.Published));
    }

    [Fact]
    public async Task Approving_is_recorded()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        var auditTrail = new AuditTrail();

        await Approver(context, auditTrail: auditTrail)
            .Handle(new ApproveEventCommand(EventId), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("EventApproved", recorded.Action);
        Assert.Equal(nameof(Event), recorded.EntityName);
        Assert.Equal(EventId, recorded.EntityId);
    }

    [Fact]
    public async Task A_refused_approval_records_nothing()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Draft));

        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Approver(context, auditTrail: auditTrail)
                .Handle(new ApproveEventCommand(EventId), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    [Fact]
    public async Task An_organizer_approving_records_nothing()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Approver(context, EventWorld.OrganizerId, UserRole.Organizer, auditTrail)
                .Handle(new ApproveEventCommand(EventId), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    [Fact]
    public async Task Approving_tells_the_organizer()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));
        var emailSender = Substitute.For<IEmailSender>();

        await Approver(context, emailSender: emailSender)
            .Handle(new ApproveEventCommand(EventId), CancellationToken.None);

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "organizer@eventticket.local" &&
                message.Subject.Contains("Angular and .NET Meetup") &&
                message.Body.Contains("approved")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_refused_approval_sends_nothing()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Draft));
        var emailSender = Substitute.For<IEmailSender>();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Approver(context, emailSender: emailSender)
                .Handle(new ApproveEventCommand(EventId), CancellationToken.None));

        await emailSender.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Approval_survives_a_failing_email_sender()
    {
        // The decision is already committed when mail runs. A dead transport must not
        // throw out of the handler: that 500 skips AuditLoggingBehavior's EventApproved
        // row and makes the Admin's retry a 409.
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));
        var emailSender = Substitute.For<IEmailSender>();
        emailSender
            .SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("the mail transport is down"));
        var auditTrail = new AuditTrail();

        var result = await Approver(context, auditTrail: auditTrail, emailSender: emailSender)
            .Handle(new ApproveEventCommand(EventId), CancellationToken.None);

        Assert.Equal(EventStatus.Published, result.Status);
        Assert.Equal(EventStatus.Published, context.Events.Single().Status);
        Assert.Equal("EventApproved", Assert.Single(auditTrail.Entries).Action);
    }

    // --- rejecting ---------------------------------------------------------------------

    [Fact]
    public async Task An_admin_can_reject_anybody_s_pending_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        var result = await Rejector(context).Handle(
            new RejectEventCommand(EventId, AReason), CancellationToken.None);

        Assert.Equal(EventStatus.Draft, result.Status);
        Assert.Equal(AReason, result.RejectionReason);
        Assert.Equal(EventStatus.Draft, context.Events.Single().Status);
        Assert.Equal(AReason, context.Events.Single().RejectionReason);
    }

    [Fact]
    public async Task Rejecting_trims_the_reason()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        var result = await Rejector(context).Handle(
            new RejectEventCommand(EventId, $"  {AReason}  "), CancellationToken.None);

        Assert.Equal(AReason, result.RejectionReason);
    }

    [Fact]
    public async Task An_organizer_cannot_reject_even_their_own_event()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Rejector(context, EventWorld.OrganizerId, UserRole.Organizer).Handle(
                new RejectEventCommand(EventId, AReason), CancellationToken.None));

        Assert.Equal(EventStatus.PendingApproval, context.Events.Single().Status);
        Assert.Null(context.Events.Single().RejectionReason);
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Published)]
    [InlineData(EventStatus.RegistrationClosed)]
    [InlineData(EventStatus.Completed)]
    [InlineData(EventStatus.Cancelled)]
    public async Task Only_a_pending_event_can_be_rejected(EventStatus status)
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: status));

        await Assert.ThrowsAsync<ConflictException>(() => Rejector(context).Handle(
            new RejectEventCommand(EventId, AReason), CancellationToken.None));

        Assert.Equal(status, context.Events.Single().Status);
    }

    [Fact]
    public async Task Rejecting_an_unknown_event_is_not_found()
    {
        await using var context = EventWorld.Create();

        await Assert.ThrowsAsync<NotFoundException>(() => Rejector(context).Handle(
            new RejectEventCommand(Guid.CreateVersion7(), AReason), CancellationToken.None));
    }

    [Fact]
    public async Task A_rejected_event_frees_its_room_for_somebody_else()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        await Rejector(context).Handle(
            new RejectEventCommand(EventId, AReason), CancellationToken.None);

        var replacementId = Guid.CreateVersion7();
        context.Seed(EventWorld.NewEvent(
            id: replacementId, organizerId: EventWorld.OtherOrganizerId, title: "Replacement"));

        var replacement = await new SubmitForApprovalCommandHandler(
                context,
                new FakeCurrentUser(EventWorld.OtherOrganizerId, UserRole.Organizer),
                new FakeRowLock(),
                new AuditTrail())
            .Handle(new SubmitForApprovalCommand(replacementId), CancellationToken.None);

        Assert.Equal(EventStatus.PendingApproval, replacement.Status);
    }

    [Fact]
    public async Task Rejecting_is_recorded()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));

        var auditTrail = new AuditTrail();

        await Rejector(context, auditTrail: auditTrail)
            .Handle(new RejectEventCommand(EventId, AReason), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("EventRejected", recorded.Action);
        Assert.Equal(nameof(Event), recorded.EntityName);
        Assert.Equal(EventId, recorded.EntityId);
    }

    [Fact]
    public async Task A_refused_rejection_records_nothing()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));

        var auditTrail = new AuditTrail();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Rejector(context, auditTrail: auditTrail)
                .Handle(new RejectEventCommand(EventId, AReason), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    [Fact]
    public async Task Rejecting_sends_the_reason_to_the_organizer()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));
        var emailSender = Substitute.For<IEmailSender>();

        await Rejector(context, emailSender: emailSender)
            .Handle(new RejectEventCommand(EventId, AReason), CancellationToken.None);

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "organizer@eventticket.local" &&
                message.Body.Contains(AReason)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_refused_rejection_sends_nothing()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.Published));
        var emailSender = Substitute.For<IEmailSender>();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Rejector(context, emailSender: emailSender)
                .Handle(new RejectEventCommand(EventId, AReason), CancellationToken.None));

        await emailSender.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rejection_survives_a_failing_email_sender()
    {
        await using var context = EventWorld.Create();
        context.Seed(EventWorld.NewEvent(id: EventId, status: EventStatus.PendingApproval));
        var emailSender = Substitute.For<IEmailSender>();
        emailSender
            .SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("the mail transport is down"));
        var auditTrail = new AuditTrail();

        var result = await Rejector(context, auditTrail: auditTrail, emailSender: emailSender)
            .Handle(new RejectEventCommand(EventId, AReason), CancellationToken.None);

        Assert.Equal(EventStatus.Draft, result.Status);
        Assert.Equal(AReason, context.Events.Single().RejectionReason);
        Assert.Equal("EventRejected", Assert.Single(auditTrail.Entries).Action);
    }

    // --- the reason is required before the handler sees it -----------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_reason_is_refused(string? reason)
    {
        var result = new RejectEventCommandValidator()
            .Validate(new RejectEventCommand(EventId, reason!));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RejectEventCommand.Reason));
    }

    [Fact]
    public void A_reason_longer_than_the_column_is_refused()
    {
        var tooLong = new string('x', EventRules.MaxRejectionReasonLength + 1);

        var result = new RejectEventCommandValidator()
            .Validate(new RejectEventCommand(EventId, tooLong));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void A_reason_at_the_cap_is_accepted()
    {
        var atCap = new string('x', EventRules.MaxRejectionReasonLength);

        var result = new RejectEventCommandValidator()
            .Validate(new RejectEventCommand(EventId, atCap));

        Assert.True(result.IsValid);
    }

    // -----------------------------------------------------------------------------------

    private static ApproveEventCommandHandler Approver(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Admin,
        AuditTrail? auditTrail = null,
        IEmailSender? emailSender = null) =>
        new(context,
            new FakeCurrentUser(userId ?? EventWorld.AdminId, role),
            auditTrail ?? new AuditTrail(),
            emailSender ?? Substitute.For<IEmailSender>(),
            NullLogger<ApproveEventCommandHandler>.Instance);

    private static RejectEventCommandHandler Rejector(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Admin,
        AuditTrail? auditTrail = null,
        IEmailSender? emailSender = null) =>
        new(context,
            new FakeCurrentUser(userId ?? EventWorld.AdminId, role),
            auditTrail ?? new AuditTrail(),
            emailSender ?? Substitute.For<IEmailSender>(),
            NullLogger<RejectEventCommandHandler>.Instance);
}
