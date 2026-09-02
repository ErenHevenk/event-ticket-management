using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Auth.Commands.Register;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Services;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class RegisterCommandHandlerTests
{
    [Fact]
    public async Task Creates_a_participant_and_returns_a_token_pair()
    {
        await using var context = TestDatabase.Create();
        var clock = new FakeClock();
        var tokenService = Substitute.For<IJwtTokenService>();
        tokenService.CreateAccessToken(Arg.Any<User>())
            .Returns(new IssuedToken("access-token", clock.UtcNow.AddMinutes(15)));
        tokenService.CreateRefreshTokenValue()
            .Returns(new IssuedToken("refresh-token", clock.UtcNow.AddDays(7)));

        var auditTrail = new AuditTrail();
        var handler = new RegisterCommandHandler(context, new PasswordHasher(), tokenService, clock, auditTrail);

        var result = await handler.Handle(
            new RegisterCommand("Nazli Katilimci", "Nazli@Example.com", "Passw0rd1"),
            CancellationToken.None);

        Assert.Equal("access-token", result.AccessToken);
        Assert.Equal("refresh-token", result.RefreshToken);

        // Lower-cased with the invariant culture, and never stored as plain text.
        var stored = Assert.Single(context.Users);
        Assert.Equal("nazli@example.com", stored.Email);
        Assert.Equal(UserRole.Participant, stored.Role);
        Assert.NotEqual("Passw0rd1", stored.PasswordHash);

        Assert.Single(context.RefreshTokens);

        // The new account is its own actor - there is no signed-in caller to attribute this
        // to, since registering is what gets a caller a token in the first place.
        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("UserRegistered", recorded.Action);
        Assert.Equal(nameof(User), recorded.EntityName);
        Assert.Equal(stored.Id, recorded.EntityId);
        Assert.Equal(stored.Id, recorded.ActorUserId);
    }

    [Fact]
    public async Task Refuses_an_email_already_registered()
    {
        await using var context = TestDatabase.Create();
        context.Users.Add(new User
        {
            Name = "Existing Account",
            Email = "taken@example.com",
            PasswordHash = "irrelevant",
            CreatedDate = FakeClock.DefaultNow,
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var auditTrail = new AuditTrail();
        var handler = new RegisterCommandHandler(
            context, new PasswordHasher(), Substitute.For<IJwtTokenService>(), new FakeClock(), auditTrail);

        // Different capitalisation, same account under the invariant-culture comparison.
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterCommand("Someone Else", "TAKEN@example.com", "Passw0rd1"),
            CancellationToken.None));

        Assert.Single(context.Users);
        Assert.Empty(auditTrail.Entries);
    }
}
