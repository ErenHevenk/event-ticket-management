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

        var handler = new RefreshCommandHandler(context, tokenService, clock);

        var result = await handler.Handle(new RefreshCommand("old-token"), CancellationToken.None);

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

        var handler = new RefreshCommandHandler(context, Substitute.For<IJwtTokenService>(), new FakeClock());

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new RefreshCommand("used-token"), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_an_expired_token()
    {
        await using var context = Arrange(
            token: "old-token", expiresAt: FakeClock.DefaultNow.AddDays(-1), revokedAt: null);

        var handler = new RefreshCommandHandler(context, Substitute.For<IJwtTokenService>(), new FakeClock());

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new RefreshCommand("old-token"), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_a_token_that_was_never_issued()
    {
        await using var context = TestDatabase.Create();

        var handler = new RefreshCommandHandler(context, Substitute.For<IJwtTokenService>(), new FakeClock());

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new RefreshCommand("never-issued"), CancellationToken.None));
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
