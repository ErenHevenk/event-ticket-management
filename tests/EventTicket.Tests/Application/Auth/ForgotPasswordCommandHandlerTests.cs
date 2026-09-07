using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Auth.Commands.ForgotPassword;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class ForgotPasswordCommandHandlerTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();

    [Fact]
    public async Task A_known_address_gets_a_token_and_an_email_with_the_link_in_it()
    {
        await using var context = Arrange();
        var clock = new FakeClock();
        var emailSender = Substitute.For<IEmailSender>();
        var auditTrail = new AuditTrail();

        await HandlerFor(context, clock: clock, emailSender: emailSender, auditTrail: auditTrail)
            .Handle(new ForgotPasswordCommand("participant@example.com"), CancellationToken.None);

        var stored = Assert.Single(context.PasswordResetTokens);
        Assert.Equal(UserId, stored.UserId);
        Assert.Null(stored.UsedAt);
        Assert.Equal(clock.UtcNow.AddMinutes(PasswordResetRules.TokenLifetimeMinutes), stored.ExpiresAt);

        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(message =>
                message.To == "participant@example.com" && message.Body.Contains(stored.Token)),
            Arg.Any<CancellationToken>());

        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("PasswordResetRequested", recorded.Action);
        Assert.Equal(UserId, recorded.EntityId);
    }

    [Fact]
    public async Task Matches_the_address_case_and_invariant_culture_insensitively()
    {
        // Mirrors RegisterCommandHandler's own comparison, for the reason the note on
        // User.Email gives: never fold with the current culture.
        await using var context = Arrange();
        var emailSender = Substitute.For<IEmailSender>();

        await HandlerFor(context, emailSender: emailSender)
            .Handle(new ForgotPasswordCommand("PARTICIPANT@EXAMPLE.COM"), CancellationToken.None);

        Assert.Single(context.PasswordResetTokens);
        await emailSender.Received(1).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_address_writes_nothing_and_sends_nothing()
    {
        // The point of the whole handler - see the type's own doc comment and ADR-0103.
        await using var context = Arrange();
        var emailSender = Substitute.For<IEmailSender>();
        var auditTrail = new AuditTrail();

        await HandlerFor(context, emailSender: emailSender, auditTrail: auditTrail)
            .Handle(new ForgotPasswordCommand("nobody@example.com"), CancellationToken.None);

        Assert.Empty(context.PasswordResetTokens);
        Assert.Empty(auditTrail.Entries);
        await emailSender.DidNotReceive().SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    // ---------------------------------------------------------------------------------------

    private static ForgotPasswordCommandHandler HandlerFor(
        ApplicationDbContext context,
        FakeClock? clock = null,
        IEmailSender? emailSender = null,
        AuditTrail? auditTrail = null)
    {
        var appUrls = Substitute.For<IAppUrlProvider>();
        appUrls.FrontendBaseUrl.Returns("http://localhost:4200");

        return new ForgotPasswordCommandHandler(
            context,
            clock ?? new FakeClock(),
            emailSender ?? Substitute.For<IEmailSender>(),
            appUrls,
            auditTrail ?? new AuditTrail());
    }

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();

        context.Users.Add(new User
        {
            Id = UserId,
            Name = "Pat Participant",
            Email = "participant@example.com",
            PasswordHash = "irrelevant",
            Role = UserRole.Participant,
            CreatedDate = FakeClock.DefaultNow,
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
