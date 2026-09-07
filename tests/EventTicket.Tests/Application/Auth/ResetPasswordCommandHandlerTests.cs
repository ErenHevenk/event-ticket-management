using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Auth.Commands.ResetPassword;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Infrastructure.Services;
using EventTicket.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class ResetPasswordCommandHandlerTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly PasswordHasher Hasher = new();

    [Fact]
    public async Task Spends_an_active_token_and_replaces_the_hash()
    {
        await using var context = Arrange(
            token: "active-token", expiresAt: FakeClock.DefaultNow.AddMinutes(30), usedAt: null);
        var auditTrail = new AuditTrail();

        await HandlerFor(context, auditTrail: auditTrail)
            .Handle(new ResetPasswordCommand("active-token", "NewPassw0rd"), CancellationToken.None);

        var user = await context.Users.FindAsync(UserId);
        Assert.NotNull(user);
        Assert.True(Hasher.Verify("NewPassw0rd", user.PasswordHash));

        var stored = await context.PasswordResetTokens.FirstAsync(token => token.Token == "active-token");
        Assert.NotNull(stored.UsedAt);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("UserPasswordReset", recorded.Action);
        Assert.Equal(UserId, recorded.EntityId);
    }

    [Fact]
    public async Task Spending_one_token_spends_every_other_active_one_for_the_same_account()
    {
        // An older reset email sitting in the same inbox should not still work once the
        // password has actually been changed.
        await using var context = Arrange(
            token: "active-token", expiresAt: FakeClock.DefaultNow.AddMinutes(30), usedAt: null);

        context.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = UserId,
            Token = "older-token",
            ExpiresAt = FakeClock.DefaultNow.AddMinutes(30),
            CreatedDate = FakeClock.DefaultNow,
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await HandlerFor(context)
            .Handle(new ResetPasswordCommand("active-token", "NewPassw0rd"), CancellationToken.None);

        var older = await context.PasswordResetTokens.FirstAsync(token => token.Token == "older-token");
        Assert.NotNull(older.UsedAt);
    }

    [Fact]
    public async Task Refuses_an_already_used_token()
    {
        await using var context = Arrange(
            token: "used-token",
            expiresAt: FakeClock.DefaultNow.AddMinutes(30),
            usedAt: FakeClock.DefaultNow.AddMinutes(-1));

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context)
            .Handle(new ResetPasswordCommand("used-token", "NewPassw0rd"), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_an_expired_token()
    {
        await using var context = Arrange(
            token: "old-token", expiresAt: FakeClock.DefaultNow.AddMinutes(-1), usedAt: null);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context)
            .Handle(new ResetPasswordCommand("old-token", "NewPassw0rd"), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_a_token_that_was_never_issued()
    {
        await using var context = TestDatabase.Create();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context)
            .Handle(new ResetPasswordCommand("never-issued", "NewPassw0rd"), CancellationToken.None));
    }

    // --- spending is serialized, not only made --------------------------------------------

    [Fact]
    public async Task Spending_takes_the_lock_on_the_reset_token_and_commits_it()
    {
        await using var context = Arrange(
            token: "active-token", expiresAt: FakeClock.DefaultNow.AddMinutes(30), usedAt: null);
        var rowLock = new FakeRowLock();

        await HandlerFor(context, rowLock: rowLock)
            .Handle(new ResetPasswordCommand("active-token", "NewPassw0rd"), CancellationToken.None);

        var lockedId = Assert.Single(rowLock.LockedPasswordResetTokens);
        var stored = await context.PasswordResetTokens.FirstAsync(token => token.Token == "active-token");
        Assert.Equal(stored.Id, lockedId);
        Assert.Equal(1, rowLock.Commits);
    }

    [Fact]
    public async Task A_refused_reset_holds_the_lock_but_never_commits_it()
    {
        await using var context = Arrange(
            token: "used-token",
            expiresAt: FakeClock.DefaultNow.AddMinutes(30),
            usedAt: FakeClock.DefaultNow.AddMinutes(-1));
        var rowLock = new FakeRowLock();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context, rowLock: rowLock)
            .Handle(new ResetPasswordCommand("used-token", "NewPassw0rd"), CancellationToken.None));

        Assert.Single(rowLock.LockedPasswordResetTokens);
        Assert.Equal(0, rowLock.Commits);
    }

    [Fact]
    public async Task A_token_that_was_never_issued_never_reaches_the_lock()
    {
        await using var context = TestDatabase.Create();
        var rowLock = new FakeRowLock();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context, rowLock: rowLock)
            .Handle(new ResetPasswordCommand("never-issued", "NewPassw0rd"), CancellationToken.None));

        Assert.Empty(rowLock.LockedPasswordResetTokens);
    }

    // ---------------------------------------------------------------------------------------

    private static ResetPasswordCommandHandler HandlerFor(
        ApplicationDbContext context,
        FakeRowLock? rowLock = null,
        AuditTrail? auditTrail = null) =>
        new(context, Hasher, new FakeClock(), rowLock ?? new FakeRowLock(), auditTrail ?? new AuditTrail());

    private static ApplicationDbContext Arrange(string token, DateTimeOffset expiresAt, DateTimeOffset? usedAt)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        context.Users.Add(new User
        {
            Id = UserId,
            Name = "Pat Participant",
            Email = "participant@example.com",
            PasswordHash = Hasher.Hash("OldPassw0rd"),
            Role = UserRole.Participant,
            CreatedDate = now,
        });

        context.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = UserId,
            Token = token,
            ExpiresAt = expiresAt,
            UsedAt = usedAt,
            CreatedDate = now,
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
