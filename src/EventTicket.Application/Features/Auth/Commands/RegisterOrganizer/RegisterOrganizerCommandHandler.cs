using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Auth.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Auth.Commands.RegisterOrganizer;

/// <summary>
/// The organizer counterpart to <c>RegisterCommandHandler</c>: same email-uniqueness check,
/// same hashing, same immediate sign-in. The one behavioural difference is
/// <see cref="User.IsApproved"/> - false until an Admin approves the account (see
/// ApproveOrganizerCommandHandler), which SubmitForApprovalCommandHandler enforces.
/// </summary>
public sealed class RegisterOrganizerCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher,
    IJwtTokenService tokenService,
    IDateTimeProvider clock,
    IAuditTrail auditTrail) : IRequestHandler<RegisterOrganizerCommand, AuthResultDto>
{
    public async Task<AuthResultDto> Handle(RegisterOrganizerCommand request, CancellationToken cancellationToken)
    {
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
            Role = UserRole.Organizer,
            OrganizationName = request.OrganizationName.Trim(),
            Phone = request.Phone.Trim(),
            IsApproved = false,
            CreatedDate = now,
        };

        context.Users.Add(user);

        auditTrail.Record("OrganizerRegistered", nameof(User), user.Id, actorUserId: user.Id);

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
