using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Auth.Commands.RegisterOrganizer;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Services;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

/// <summary>
/// The organizer counterpart to <c>RegisterCommandHandlerTests</c>. The one behavioural
/// difference from a participant's registration is <see cref="User.IsApproved"/> - false
/// until an Admin approves the account (see ApproveOrganizerCommandHandlerTests), which
/// SubmitForApprovalCommandHandler enforces.
/// </summary>
public class RegisterOrganizerCommandHandlerTests
{
    [Fact]
    public async Task Creates_an_unapproved_organizer_and_returns_a_token_pair()
    {
        await using var context = TestDatabase.Create();
        var clock = new FakeClock();
        var tokenService = Substitute.For<IJwtTokenService>();
        tokenService.CreateAccessToken(Arg.Any<User>())
            .Returns(new IssuedToken("access-token", clock.UtcNow.AddMinutes(15)));
        tokenService.CreateRefreshTokenValue()
            .Returns(new IssuedToken("refresh-token", clock.UtcNow.AddDays(7)));

        var auditTrail = new AuditTrail();
        var handler = new RegisterOrganizerCommandHandler(
            context, new PasswordHasher(), tokenService, clock, auditTrail);

        var result = await handler.Handle(
            new RegisterOrganizerCommand(
                "Olivia Organizer", "Riverside Events Co.", "Olivia@Example.com", "+90 555 123 45 67", "Passw0rd1"),
            CancellationToken.None);

        Assert.Equal("access-token", result.AccessToken);
        Assert.Equal("refresh-token", result.RefreshToken);

        var stored = Assert.Single(context.Users);
        Assert.Equal("olivia@example.com", stored.Email);
        Assert.Equal(UserRole.Organizer, stored.Role);
        Assert.Equal("Riverside Events Co.", stored.OrganizationName);
        Assert.Equal("+90 555 123 45 67", stored.Phone);
        Assert.False(stored.IsApproved);
        Assert.NotEqual("Passw0rd1", stored.PasswordHash);

        Assert.Single(context.RefreshTokens);

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("OrganizerRegistered", recorded.Action);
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
        var handler = new RegisterOrganizerCommandHandler(
            context, new PasswordHasher(), Substitute.For<IJwtTokenService>(), new FakeClock(), auditTrail);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new RegisterOrganizerCommand(
                "Someone Else", "Some Org", "TAKEN@example.com", "+90 555 000 00 00", "Passw0rd1"),
            CancellationToken.None));

        Assert.Single(context.Users);
        Assert.Empty(auditTrail.Entries);
    }
}
