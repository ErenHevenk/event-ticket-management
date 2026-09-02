using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Common;

/// <summary>
/// The behavior itself, apart from any one handler - what a handler recorded through
/// <see cref="IAuditTrail"/> is what ends up in <c>AuditLogs</c>, in the shape
/// <c>RegisterCommandHandlerTests</c> and <c>UpdateCurrentUserCommandHandlerTests</c> only
/// check indirectly by asserting on the trail, not the table.
/// </summary>
public class AuditLoggingBehaviorTests
{
    private sealed record FakeRequest;

    [Fact]
    public async Task Writes_nothing_when_the_handler_recorded_nothing()
    {
        await using var context = TestDatabase.Create();
        var behavior = BehaviorFor(context, out _);

        var result = await behavior.Handle(new FakeRequest(), Next, CancellationToken.None);

        Assert.Equal("done", result);
        Assert.Empty(context.AuditLogs);
    }

    [Fact]
    public async Task Attributes_a_recorded_entry_to_the_signed_in_caller_by_default()
    {
        await using var context = TestDatabase.Create();
        var userId = Guid.CreateVersion7();
        var entityId = Guid.CreateVersion7();
        var behavior = BehaviorFor(context, out var auditTrail, currentUserId: userId);

        auditTrail.Record("EventPublished", "Event", entityId);
        await behavior.Handle(new FakeRequest(), Next, CancellationToken.None);

        var stored = Assert.Single(context.AuditLogs);
        Assert.Equal("EventPublished", stored.Action);
        Assert.Equal("Event", stored.EntityName);
        Assert.Equal(entityId, stored.EntityId);
        Assert.Equal(userId, stored.UserId);
    }

    [Fact]
    public async Task An_explicit_actor_overrides_the_signed_in_caller()
    {
        await using var context = TestDatabase.Create();
        var signedInUser = Guid.CreateVersion7();
        var actualActor = Guid.CreateVersion7();
        var behavior = BehaviorFor(context, out var auditTrail, currentUserId: signedInUser);

        // Registration's own shape: the new account is the actor, not whoever - if anyone -
        // the request happens to be signed in as.
        auditTrail.Record("UserRegistered", "User", actualActor, actorUserId: actualActor);
        await behavior.Handle(new FakeRequest(), Next, CancellationToken.None);

        var stored = Assert.Single(context.AuditLogs);
        Assert.Equal(actualActor, stored.UserId);
    }

    [Fact]
    public async Task Records_every_entry_from_a_request_that_logged_more_than_one()
    {
        await using var context = TestDatabase.Create();
        var behavior = BehaviorFor(context, out var auditTrail);

        auditTrail.Record("First", "Thing", Guid.CreateVersion7());
        auditTrail.Record("Second", "OtherThing", Guid.CreateVersion7());
        await behavior.Handle(new FakeRequest(), Next, CancellationToken.None);

        Assert.Equal(2, context.AuditLogs.Count());
    }

    [Fact]
    public async Task A_failed_write_is_logged_and_never_reaches_the_caller()
    {
        // The operation the trail is describing already committed by the time this runs -
        // see RegisterCommandHandler, whose own SaveChangesAsync happens first. A caller who
        // just registered an account must not see that fail because the trail about it did.
        var context = Substitute.For<IApplicationDbContext>();
        context.AuditLogs.Returns(Substitute.For<DbSet<AuditLog>>());
        context.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("the database is unreachable"));

        var auditTrail = new AuditTrail();
        auditTrail.Record("Whatever", "Thing", Guid.CreateVersion7());

        var behavior = new AuditLoggingBehavior<FakeRequest, string>(
            context,
            auditTrail,
            new FakeCurrentUser(Guid.CreateVersion7(), UserRole.Participant),
            new FakeClock(),
            NullLogger<AuditLoggingBehavior<FakeRequest, string>>.Instance);

        var result = await behavior.Handle(new FakeRequest(), Next, CancellationToken.None);

        Assert.Equal("done", result);
    }

    private static Task<string> Next(CancellationToken cancellationToken = default) => Task.FromResult("done");

    private static AuditLoggingBehavior<FakeRequest, string> BehaviorFor(
        ApplicationDbContext context, out AuditTrail auditTrail, Guid? currentUserId = null)
    {
        auditTrail = new AuditTrail();
        return new AuditLoggingBehavior<FakeRequest, string>(
            context,
            auditTrail,
            new FakeCurrentUser(currentUserId, UserRole.Participant),
            new FakeClock(),
            NullLogger<AuditLoggingBehavior<FakeRequest, string>>.Instance);
    }
}
