using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Auth.Commands.Login;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Infrastructure.Services;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class LoginCommandHandlerTests
{
    [Fact]
    public async Task Signs_in_with_the_right_password_and_returns_a_token_pair()
    {
        var hasher = new PasswordHasher();
        await using var context = Arrange(hasher.Hash("Passw0rd1"));
        var clock = new FakeClock();
        var tokenService = Substitute.For<IJwtTokenService>();
        tokenService.CreateAccessToken(Arg.Any<User>())
            .Returns(new IssuedToken("access-token", clock.UtcNow.AddMinutes(15)));
        tokenService.CreateRefreshTokenValue()
            .Returns(new IssuedToken("refresh-token", clock.UtcNow.AddDays(7)));

        var handler = new LoginCommandHandler(context, hasher, tokenService, clock);

        var result = await handler.Handle(
            new LoginCommand("participant@example.com", "Passw0rd1"), CancellationToken.None);

        Assert.Equal("access-token", result.AccessToken);
        Assert.Single(context.RefreshTokens);
    }

    [Fact]
    public async Task Refuses_the_wrong_password()
    {
        var hasher = new PasswordHasher();
        await using var context = Arrange(hasher.Hash("Passw0rd1"));
        var handler = new LoginCommandHandler(
            context, hasher, Substitute.For<IJwtTokenService>(), new FakeClock());

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new LoginCommand("participant@example.com", "wrong-password"), CancellationToken.None));
    }

    [Fact]
    public async Task An_unregistered_email_fails_with_the_same_message_as_a_wrong_password()
    {
        // Telling the two apart would let a caller discover which emails are registered.
        var hasher = new PasswordHasher();
        await using var context = Arrange(hasher.Hash("Passw0rd1"));
        var handler = new LoginCommandHandler(
            context, hasher, Substitute.For<IJwtTokenService>(), new FakeClock());

        var unknownEmail = await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new LoginCommand("nobody@example.com", "Passw0rd1"), CancellationToken.None));

        var wrongPassword = await Assert.ThrowsAsync<InvalidCredentialsException>(() => handler.Handle(
            new LoginCommand("participant@example.com", "wrong-password"), CancellationToken.None));

        Assert.Equal(wrongPassword.Message, unknownEmail.Message);
    }

    private static ApplicationDbContext Arrange(string passwordHash)
    {
        var context = TestDatabase.Create();

        context.Users.Add(new User
        {
            Name = "Pat Participant",
            Email = "participant@example.com",
            PasswordHash = passwordHash,
            CreatedDate = FakeClock.DefaultNow,
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
