using EventTicket.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Auth.Commands.Logout;

/// <summary>
/// Revokes the presented refresh token. An unknown or already revoked token is treated the
/// same as success: signing out is idempotent, and distinguishing the cases in the response
/// would only help someone guessing at tokens.
/// </summary>
public sealed class LogoutCommandHandler(IApplicationDbContext context, IDateTimeProvider clock)
    : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var stored = await context.RefreshTokens
            .FirstOrDefaultAsync(token => token.Token == request.RefreshToken, cancellationToken);

        if (stored is null || stored.RevokedAt is not null)
        {
            return;
        }

        stored.RevokedAt = clock.UtcNow;

        await context.SaveChangesAsync(cancellationToken);
    }
}
