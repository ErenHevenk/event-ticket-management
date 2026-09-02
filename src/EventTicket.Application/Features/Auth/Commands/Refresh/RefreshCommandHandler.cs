using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Auth.Dtos;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Auth.Commands.Refresh;

/// <summary>
/// A refresh token is single-use: rotation revokes the presented one and issues a fresh
/// pair in the same request, so a token replayed after its rightful owner has already used
/// it once is rejected rather than accepted twice. See ADR-0100.
/// </summary>
public sealed class RefreshCommandHandler(
    IApplicationDbContext context,
    IJwtTokenService tokenService,
    IDateTimeProvider clock) : IRequestHandler<RefreshCommand, AuthResultDto>
{
    public async Task<AuthResultDto> Handle(RefreshCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        var stored = await context.RefreshTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(token => token.Token == request.RefreshToken, cancellationToken);

        if (stored is null || stored.User is null || !stored.IsActive(now))
        {
            throw new InvalidCredentialsException(
                "The refresh token is invalid, expired or has already been used.");
        }

        stored.RevokedAt = now;

        var accessToken = tokenService.CreateAccessToken(stored.User);
        var newRefreshToken = tokenService.CreateRefreshTokenValue();

        context.RefreshTokens.Add(new RefreshToken
        {
            UserId = stored.UserId,
            Token = newRefreshToken.Value,
            ExpiresAt = newRefreshToken.ExpiresAt,
            CreatedDate = now,
        });

        await context.SaveChangesAsync(cancellationToken);

        return new AuthResultDto(
            accessToken.Value, accessToken.ExpiresAt, newRefreshToken.Value, newRefreshToken.ExpiresAt);
    }
}
