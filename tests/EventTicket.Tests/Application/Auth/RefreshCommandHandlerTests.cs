using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Auth.Commands.Refresh;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class RefreshCommandHandlerTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();

    [Fact]
    public async Task Rotates_an_active_token_into_a_fresh_pair()
    {
        await using var context = Arrange(token: "old-token", expiresAt: FakeClock.DefaultNow.AddDays(1), revokedAt: null);

        var clock = new FakeClock();
        var tokenService = Substitute.For<IJwtTokenService>();
        tokenService.CreateAccessToken(Arg.Any<User>())
            .Returns(new IssuedToken("new-access-token", clock.UtcNow.AddMinutes(15)));
        tokenService.CreateRefreshTokenValue()
            .Returns(new IssuedToken("new-refresh-token", clock.UtcNow.AddDays(7)));

        var result = await HandlerFor(context, tokenService: tokenService, clock: clock)
            .Handle(new RefreshCommand("old-token"), CancellationToken.None);

        Assert.Equal("new-access-token", result.AccessToken);
        Assert.Equal("new-refresh-token", result.RefreshToken);

        var old = await context.RefreshTokens.FirstAsync(token => token.Token == "old-token");
        Assert.NotNull(old.RevokedAt);
        Assert.Equal(2, context.RefreshTokens.Count());
    }

    [Fact]
    public async Task Refuses_a_token_already_used_once()
    {
        await using var context = Arrange(
            token: "used-token",
            expiresAt: FakeClock.DefaultNow.AddDays(1),
            revokedAt: FakeClock.DefaultNow.AddMinutes(-1));

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context)
            .Handle(new RefreshCommand("used-token"), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_an_expired_token()
    {
        await using var context = Arrange(
            token: "old-token", expiresAt: FakeClock.DefaultNow.AddDays(-1), revokedAt: null);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context)
            .Handle(new RefreshCommand("old-token"), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_a_token_that_was_never_issued()
    {
        await using var context = TestDatabase.Create();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context)
            .Handle(new RefreshCommand("never-issued"), CancellationToken.None));
    }

    // --- rotation is serialized, not only made -------------------------------------------

    [Fact]
    public async Task Rotating_takes_the_lock_on_the_refresh_token_and_commits_it()
    {
        // ADR-0100's guarantee, asserted rather than assumed - see PR #12 review.
        await using var context = Arrange(token: "old-token", expiresAt: FakeClock.DefaultNow.AddDays(1), revokedAt: null);
        var rowLock = new FakeRowLock();

        await HandlerFor(context, rowLock: rowLock)
            .Handle(new RefreshCommand("old-token"), CancellationToken.None);

        var lockedId = Assert.Single(rowLock.LockedRefreshTokens);
        var stored = await context.RefreshTokens.FirstAsync(token => token.Token == "old-token");
        Assert.Equal(stored.Id, lockedId);
        Assert.Equal(1, rowLock.Commits);
    }

    [Fact]
    public async Task A_refused_refresh_holds_the_lock_but_never_commits_it()
    {
        // Not committing is what rolls the transaction back, so a refusal must not commit.
        await using var context = Arrange(
            token: "used-token",
            expiresAt: FakeClock.DefaultNow.AddDays(1),
            revokedAt: FakeClock.DefaultNow.AddMinutes(-1));
        var rowLock = new FakeRowLock();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context, rowLock: rowLock)
            .Handle(new RefreshCommand("used-token"), CancellationToken.None));

        Assert.Single(rowLock.LockedRefreshTokens);
        Assert.Equal(0, rowLock.Commits);
    }

    [Fact]
    public async Task A_token_that_was_never_issued_never_reaches_the_lock()
    {
        // Nothing to lock for a row that does not exist - the lookup that finds the id to
        // lock on is what refuses it first.
        await using var context = TestDatabase.Create();
        var rowLock = new FakeRowLock();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => HandlerFor(context, rowLock: rowLock)
            .Handle(new RefreshCommand("never-issued"), CancellationToken.None));

        Assert.Empty(rowLock.LockedRefreshTokens);
    }

    // ---------------------------------------------------------------------------------------

    private static RefreshCommandHandler HandlerFor(
        ApplicationDbContext context,
        IJwtTokenService? tokenService = null,
        FakeClock? clock = null,
        FakeRowLock? rowLock = null) =>
        new(context,
            tokenService ?? DefaultTokenService(),
            clock ?? new FakeClock(),
            rowLock ?? new FakeRowLock());

    /// <summary>
    /// An unconfigured Substitute answers a reference-typed call with null, and IssuedToken
    /// is a record - a class. A test that only cares whether rotation happened, not what the
    /// new tokens are, still runs the handler all the way through to building AuthResultDto
    /// from them, so it needs this rather than a bare Substitute.For.
    /// </summary>
    private static IJwtTokenService DefaultTokenService()
    {
        var tokenService = Substitute.For<IJwtTokenService>();
        tokenService.CreateAccessToken(Arg.Any<User>())
            .Returns(new IssuedToken("access-token", FakeClock.DefaultNow.AddMinutes(15)));
        tokenService.CreateRefreshTokenValue()
            .Returns(new IssuedToken("refresh-token", FakeClock.DefaultNow.AddDays(7)));
        return tokenService;
    }

    private static ApplicationDbContext Arrange(string token, DateTimeOffset expiresAt, DateTimeOffset? revokedAt)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;

        context.Users.Add(new User
        {
            Id = UserId,
            Name = "Pat Participant",
            Email = "participant@example.com",
            PasswordHash = "irrelevant",
            CreatedDate = now,
        });

        context.RefreshTokens.Add(new RefreshToken
        {
            UserId = UserId,
            Token = token,
            ExpiresAt = expiresAt,
            RevokedAt = revokedAt,
            CreatedDate = now,
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
