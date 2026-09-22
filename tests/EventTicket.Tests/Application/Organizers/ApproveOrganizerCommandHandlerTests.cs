using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Organizers.Commands.ApproveOrganizer;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace EventTicket.Tests.Application.Organizers;

/// <summary>
/// An Admin deciding whether an organizer account may submit events for approval - a
/// different decision from approving one of their events (ADR-0016), and a different queue
/// (ADR-0316).
/// </summary>
public class ApproveOrganizerCommandHandlerTests
{
    private static readonly Guid AdminId = Guid.CreateVersion7();

    [Fact]
    public async Task An_admin_can_approve_a_pending_organizer()
    {
        await using var context = TestDatabase.Create();
        var organizer = PendingOrganizer();
        context.Users.Add(organizer);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await Approver(context).Handle(
            new ApproveOrganizerCommand(organizer.Id), CancellationToken.None);

        Assert.True(result.IsApproved);
        Assert.True(Assert.Single(context.Users).IsApproved);
    }

    [Fact]
    public async Task Approving_tells_the_organizer()
    {
        await using var context = TestDatabase.Create();
        var organizer = PendingOrganizer();
        context.Users.Add(organizer);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var emailSender = Substitute.For<IEmailSender>();

        await Approver(context, emailSender: emailSender).Handle(
            new ApproveOrganizerCommand(organizer.Id), CancellationToken.None);

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "olivia@example.com" && message.Body.Contains("approved")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Approving_is_recorded()
    {
        await using var context = TestDatabase.Create();
        var organizer = PendingOrganizer();
        context.Users.Add(organizer);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var auditTrail = new AuditTrail();

        await Approver(context, auditTrail: auditTrail).Handle(
            new ApproveOrganizerCommand(organizer.Id), CancellationToken.None);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("OrganizerApproved", recorded.Action);
        Assert.Equal(nameof(User), recorded.EntityName);
        Assert.Equal(organizer.Id, recorded.EntityId);
    }

    [Fact]
    public async Task An_organizer_cannot_approve_another_organizer()
    {
        await using var context = TestDatabase.Create();
        var organizer = PendingOrganizer();
        context.Users.Add(organizer);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Approver(context, Guid.CreateVersion7(), UserRole.Organizer).Handle(
                new ApproveOrganizerCommand(organizer.Id), CancellationToken.None));

        Assert.False(Assert.Single(context.Users).IsApproved);
    }

    [Fact]
    public async Task Refuses_a_user_who_is_not_an_organizer()
    {
        await using var context = TestDatabase.Create();
        var participant = new User
        {
            Name = "Pat Participant",
            Email = "pat@example.com",
            PasswordHash = "irrelevant",
            Role = UserRole.Participant,
            CreatedDate = FakeClock.DefaultNow,
        };
        context.Users.Add(participant);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Approver(context).Handle(
            new ApproveOrganizerCommand(participant.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Approving_an_already_approved_organizer_is_a_no_op()
    {
        await using var context = TestDatabase.Create();
        var organizer = PendingOrganizer();
        organizer.IsApproved = true;
        context.Users.Add(organizer);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var auditTrail = new AuditTrail();
        var emailSender = Substitute.For<IEmailSender>();

        var result = await Approver(context, auditTrail: auditTrail, emailSender: emailSender).Handle(
            new ApproveOrganizerCommand(organizer.Id), CancellationToken.None);

        Assert.True(result.IsApproved);
        Assert.Empty(auditTrail.Entries);
        await emailSender.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reports_an_unknown_account_as_not_found()
    {
        await using var context = TestDatabase.Create();

        await Assert.ThrowsAsync<NotFoundException>(() => Approver(context).Handle(
            new ApproveOrganizerCommand(Guid.CreateVersion7()), CancellationToken.None));
    }

    [Fact]
    public async Task Approval_survives_a_failing_email_sender()
    {
        // The decision is already committed when mail runs - same ADR-0017 principle
        // ApproveEventCommandHandler already follows.
        await using var context = TestDatabase.Create();
        var organizer = PendingOrganizer();
        context.Users.Add(organizer);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var emailSender = Substitute.For<IEmailSender>();
        emailSender
            .SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("the mail transport is down"));
        var auditTrail = new AuditTrail();

        var result = await Approver(context, auditTrail: auditTrail, emailSender: emailSender).Handle(
            new ApproveOrganizerCommand(organizer.Id), CancellationToken.None);

        Assert.True(result.IsApproved);
        Assert.Equal("OrganizerApproved", Assert.Single(auditTrail.Entries).Action);
    }

    private static User PendingOrganizer() => new()
    {
        Name = "Olivia Organizer",
        Email = "olivia@example.com",
        PasswordHash = "irrelevant",
        Role = UserRole.Organizer,
        OrganizationName = "Riverside Events Co.",
        Phone = "+90 555 123 45 67",
        IsApproved = false,
        CreatedDate = FakeClock.DefaultNow,
    };

    private static ApproveOrganizerCommandHandler Approver(
        ApplicationDbContext context,
        Guid? userId = null,
        UserRole role = UserRole.Admin,
        AuditTrail? auditTrail = null,
        IEmailSender? emailSender = null) =>
        new(context,
            new FakeCurrentUser(userId ?? AdminId, role),
            auditTrail ?? new AuditTrail(),
            emailSender ?? Substitute.For<IEmailSender>(),
            NullLogger<ApproveOrganizerCommandHandler>.Instance);
}
