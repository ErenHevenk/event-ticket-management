using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Auth.Commands.ChangePassword;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Infrastructure.Services;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class ChangePasswordCommandHandlerTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly PasswordHasher Hasher = new();

    [Fact]
    public async Task Replaces_the_hash_once_the_current_password_checks_out()
    {
        await using var context = Arrange();
        var auditTrail = new AuditTrail();
        var handler = new ChangePasswordCommandHandler(
            context, new FakeCurrentUser(UserId, UserRole.Participant), Hasher, auditTrail);

        await handler.Handle(
            new ChangePasswordCommand("OldPassw0rd", "NewPassw0rd"), CancellationToken.None);

        var stored = await context.Users.FindAsync(UserId);
        Assert.NotNull(stored);
        Assert.True(Hasher.Verify("NewPassw0rd", stored.PasswordHash));
        Assert.False(Hasher.Verify("OldPassw0rd", stored.PasswordHash));

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("UserPasswordChanged", recorded.Action);
        Assert.Equal(nameof(User), recorded.EntityName);
        Assert.Equal(UserId, recorded.EntityId);
    }

    [Fact]
    public async Task Refuses_a_wrong_current_password_and_leaves_the_hash_untouched()
    {
        await using var context = Arrange();
        var auditTrail = new AuditTrail();
        var handler = new ChangePasswordCommandHandler(
            context, new FakeCurrentUser(UserId, UserRole.Participant), Hasher, auditTrail);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new ChangePasswordCommand("WrongPassword1", "NewPassw0rd"), CancellationToken.None));

        var stored = await context.Users.FindAsync(UserId);
        Assert.NotNull(stored);
        Assert.True(Hasher.Verify("OldPassw0rd", stored.PasswordHash));
        Assert.Empty(auditTrail.Entries);
    }

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();

        context.Users.Add(new User
        {
            Id = UserId,
            Name = "Pat Participant",
            Email = "participant@example.com",
            PasswordHash = Hasher.Hash("OldPassw0rd"),
            Role = UserRole.Participant,
            CreatedDate = FakeClock.DefaultNow,
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
