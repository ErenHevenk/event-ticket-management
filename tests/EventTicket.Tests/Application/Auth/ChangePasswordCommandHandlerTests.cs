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
    private static readonly Guid OtherUserId = Guid.CreateVersion7();
    private static readonly PasswordHasher Hasher = new();
    private static readonly FakeClock Clock = new();

    [Fact]
    public async Task Replaces_the_hash_once_the_current_password_checks_out()
    {
        await using var context = Arrange();
        var auditTrail = new AuditTrail();
        var handler = new ChangePasswordCommandHandler(
            context, new FakeCurrentUser(UserId, UserRole.Participant), Hasher, Clock, auditTrail);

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
            context, new FakeCurrentUser(UserId, UserRole.Participant), Hasher, Clock, auditTrail);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new ChangePasswordCommand("WrongPassword1", "NewPassw0rd"), CancellationToken.None));

        var stored = await context.Users.FindAsync(UserId);
        Assert.NotNull(stored);
        Assert.True(Hasher.Verify("OldPassw0rd", stored.PasswordHash));
        Assert.Empty(auditTrail.Entries);
    }

    // --- Every session the account has ends with the password (#59) ------------------------

    [Fact]
    public async Task Revokes_every_live_refresh_token_the_account_has_including_the_callers_own()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        await handler.Handle(
            new ChangePasswordCommand("OldPassw0rd", "NewPassw0rd"), CancellationToken.None);

        var mine = context.RefreshTokens.Where(token => token.UserId == UserId).ToList();
        Assert.Equal(3, mine.Count);
        Assert.All(mine, token => Assert.NotNull(token.RevokedAt));
    }

    [Fact]
    public async Task Leaves_another_accounts_sessions_alone()
    {
        // The control. Without it, a revocation that forgot its `UserId` filter would pass the
        // test above just as well.
        await using var context = Arrange();
        var handler = HandlerFor(context);

        await handler.Handle(
            new ChangePasswordCommand("OldPassw0rd", "NewPassw0rd"), CancellationToken.None);

        var theirs = Assert.Single(context.RefreshTokens.Where(token => token.UserId == OtherUserId));
        Assert.Null(theirs.RevokedAt);
    }

    [Fact]
    public async Task Leaves_an_already_revoked_token_stamped_with_the_time_it_was_actually_revoked()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        await handler.Handle(
            new ChangePasswordCommand("OldPassw0rd", "NewPassw0rd"), CancellationToken.None);

        var signedOutEarlier = Assert.Single(
            context.RefreshTokens.Where(token => token.Token == "already-signed-out"));
        Assert.Equal(RevokedEarlier, signedOutEarlier.RevokedAt);
    }

    [Fact]
    public async Task Revokes_nothing_when_the_current_password_is_wrong()
    {
        await using var context = Arrange();
        var handler = HandlerFor(context);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new ChangePasswordCommand("WrongPassword1", "NewPassw0rd"), CancellationToken.None));

        var stillLive = context.RefreshTokens
            .Where(token => token.UserId == UserId && token.RevokedAt == null)
            .ToList();
        Assert.Equal(2, stillLive.Count);
    }

    private static ChangePasswordCommandHandler HandlerFor(ApplicationDbContext context) =>
        new(context, new FakeCurrentUser(UserId, UserRole.Participant), Hasher, Clock, new AuditTrail());

    private static readonly DateTimeOffset RevokedEarlier = FakeClock.DefaultNow.AddDays(-3);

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

        context.Users.Add(new User
        {
            Id = OtherUserId,
            Name = "Robin Participant",
            Email = "other@example.com",
            PasswordHash = Hasher.Hash("OtherPassw0rd"),
            Role = UserRole.Participant,
            CreatedDate = FakeClock.DefaultNow,
        });

        // Two live sessions for the caller - a second device is the ordinary case, and it is
        // also the shape the issue describes: somebody else holding one of them. Plus one
        // already signed out, so re-stamping it would be visible.
        context.RefreshTokens.AddRange(
            new RefreshToken
            {
                UserId = UserId,
                Token = "this-browser",
                ExpiresAt = FakeClock.DefaultNow.AddDays(7),
                CreatedDate = FakeClock.DefaultNow,
            },
            new RefreshToken
            {
                UserId = UserId,
                Token = "the-other-device",
                ExpiresAt = FakeClock.DefaultNow.AddDays(7),
                CreatedDate = FakeClock.DefaultNow,
            },
            new RefreshToken
            {
                UserId = UserId,
                Token = "already-signed-out",
                ExpiresAt = FakeClock.DefaultNow.AddDays(7),
                RevokedAt = RevokedEarlier,
                CreatedDate = FakeClock.DefaultNow.AddDays(-4),
            },
            new RefreshToken
            {
                UserId = OtherUserId,
                Token = "somebody-elses",
                ExpiresAt = FakeClock.DefaultNow.AddDays(7),
                CreatedDate = FakeClock.DefaultNow,
            });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
