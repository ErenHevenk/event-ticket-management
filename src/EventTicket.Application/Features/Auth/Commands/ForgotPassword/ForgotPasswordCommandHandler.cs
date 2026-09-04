using System.Security.Cryptography;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Auth.Commands.ForgotPassword;

/// <summary>
/// An unknown address gets back exactly what a known one does: no content, no error, no
/// hint which case this was. The same rule <see cref="Logout.LogoutCommandHandler"/> follows
/// for the same reason - distinguishing the cases here would only help someone guessing at
/// addresses. See ADR-0103.
/// </summary>
public sealed class ForgotPasswordCommandHandler(
    IApplicationDbContext context,
    IDateTimeProvider clock,
    IEmailSender emailSender,
    IAppUrlProvider appUrls,
    IAuditTrail auditTrail) : IRequestHandler<ForgotPasswordCommand>
{
    public async Task Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var user = await context.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
        if (user is null)
        {
            return;
        }

        var now = clock.UtcNow;

        // 64 random bytes, base64url - opaque and meaningless outside a lookup against
        // password_reset_tokens, the same shape IJwtTokenService.CreateRefreshTokenValue
        // uses for the same reason. Base64UrlEncoder lives in a package only Infrastructure
        // references, so this is the plain-.NET equivalent rather than a new dependency here.
        var token = ToBase64Url(RandomNumberGenerator.GetBytes(64));

        context.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.Id,
            Token = token,
            ExpiresAt = now.AddMinutes(PasswordResetRules.TokenLifetimeMinutes),
            CreatedDate = now,
        });

        auditTrail.Record("PasswordResetRequested", nameof(User), user.Id);

        await context.SaveChangesAsync(cancellationToken);

        var resetLink = $"{appUrls.FrontendBaseUrl}/reset-password?token={token}";

        await emailSender.SendAsync(
            new EmailMessage(
                user.Email,
                "Reset your password",
                $"""
                 Hi {user.Name},

                 Somebody asked to reset the password on this account. If that was you, use
                 the link below - it works once and expires in {PasswordResetRules.TokenLifetimeMinutes} minutes.

                 {resetLink}

                 If you did not request this, you can ignore this email and nothing will change.
                 """),
            cancellationToken);
    }

    private static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
