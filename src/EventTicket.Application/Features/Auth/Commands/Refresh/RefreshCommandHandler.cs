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
    IDateTimeProvider clock,
    IRowLock rowLock) : IRequestHandler<RefreshCommand, AuthResultDto>
{
    public async Task<AuthResultDto> Handle(RefreshCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        // Finds the row to lock; the check that decides anything happens only after the lock
        // is held, below, so a token that changes between this lookup and the lock is simply
        // re-read rather than trusted.
        var tokenId = await context.RefreshTokens
            .Where(token => token.Token == request.RefreshToken)
            .Select(token => (Guid?)token.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (tokenId is null)
        {
            throw new InvalidCredentialsException(
                "The refresh token is invalid, expired or has already been used.");
        }

        // Two requests presenting the same refresh token both reach this line, but only one
        // holds the lock at a time. The loser sees whatever the winner already committed -
        // an already-revoked row - instead of racing it on the same unrevoked snapshot the
        // way a plain read-check-write would. See PR #12 review.
        await using var @lock = await rowLock.OnRefreshTokenAsync(tokenId.Value, cancellationToken);

        var stored = await context.RefreshTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(token => token.Id == tokenId.Value, cancellationToken);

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
        await @lock.CommitAsync(cancellationToken);

        return new AuthResultDto(
            accessToken.Value, accessToken.ExpiresAt, newRefreshToken.Value, newRefreshToken.ExpiresAt);
    }
}
