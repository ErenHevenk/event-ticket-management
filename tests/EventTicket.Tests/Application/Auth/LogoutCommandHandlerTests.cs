using EventTicket.Application.Features.Auth.Commands.Logout;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class LogoutCommandHandlerTests
{
    [Fact]
    public async Task Revokes_an_active_token()
    {
        await using var context = Arrange(token: "active-token", revokedAt: null);
        var clock = new FakeClock();
        var handler = new LogoutCommandHandler(context, clock);

        await handler.Handle(new LogoutCommand("active-token"), CancellationToken.None);

        var stored = await context.RefreshTokens.FirstAsync(token => token.Token == "active-token");
        Assert.Equal(clock.UtcNow, stored.RevokedAt);
    }

    [Fact]
    public async Task Does_nothing_for_a_token_that_was_never_issued()
    {
        // Signing out is idempotent: an unknown token is not an error.
        await using var context = TestDatabase.Create();
        var handler = new LogoutCommandHandler(context, new FakeClock());

        await handler.Handle(new LogoutCommand("never-issued"), CancellationToken.None);
    }

    [Fact]
    public async Task Leaves_an_already_revoked_token_untouched()
    {
        var revokedAt = FakeClock.DefaultNow.AddMinutes(-5);
        await using var context = Arrange(token: "used-token", revokedAt: revokedAt);
        var handler = new LogoutCommandHandler(context, new FakeClock());

        await handler.Handle(new LogoutCommand("used-token"), CancellationToken.None);

        var stored = await context.RefreshTokens.FirstAsync(token => token.Token == "used-token");
        Assert.Equal(revokedAt, stored.RevokedAt);
    }

    private static ApplicationDbContext Arrange(string token, DateTimeOffset? revokedAt)
    {
        var context = TestDatabase.Create();
        var now = FakeClock.DefaultNow;
        var userId = Guid.CreateVersion7();

        context.Users.Add(new User
        {
            Id = userId,
            Name = "Pat Participant",
            Email = "participant@example.com",
            PasswordHash = "irrelevant",
            CreatedDate = now,
        });

        context.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            Token = token,
            ExpiresAt = now.AddDays(7),
            RevokedAt = revokedAt,
            CreatedDate = now,
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
