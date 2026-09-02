using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Auth.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Auth.Commands.Register;

/// <summary>
/// Public registration always creates a Participant. Admin, Organizer and Staff accounts
/// are created by an admin through a separate path - see docs/BUSINESS_RULES.md - not
/// chosen by whoever fills in this form.
/// </summary>
public sealed class RegisterCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher,
    IJwtTokenService tokenService,
    IDateTimeProvider clock,
    IAuditTrail auditTrail) : IRequestHandler<RegisterCommand, AuthResultDto>
{
    public async Task<AuthResultDto> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        // Lower-cased with the invariant culture, matching how the seeded accounts and the
        // unique index compare - see the note on User.Email.
        var email = request.Email.Trim().ToLowerInvariant();

        var emailTaken = await context.Users.AnyAsync(user => user.Email == email, cancellationToken);
        if (emailTaken)
        {
            throw new ConflictException($"An account with the email '{email}' already exists.");
        }

        var now = clock.UtcNow;

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            PasswordHash = passwordHasher.Hash(request.Password),
            Role = UserRole.Participant,
            CreatedDate = now,
        };

        context.Users.Add(user);

        // The actor is the account itself: registration happens before there is a token to
        // be signed in with, so there is no caller for AuditLoggingBehavior to fall back to.
        auditTrail.Record("UserRegistered", nameof(User), user.Id, actorUserId: user.Id);

        var accessToken = tokenService.CreateAccessToken(user);
        var refreshToken = tokenService.CreateRefreshTokenValue();

        context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            Token = refreshToken.Value,
            ExpiresAt = refreshToken.ExpiresAt,
            CreatedDate = now,
        });

        await context.SaveChangesAsync(cancellationToken);

        return new AuthResultDto(
            accessToken.Value, accessToken.ExpiresAt, refreshToken.Value, refreshToken.ExpiresAt);
    }
}
