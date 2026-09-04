using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Auth.Commands.ResetPassword;

/// <summary>
/// A reset token is single-use, the same shape as refresh rotation (ADR-0100): the row lock
/// makes "look it up, check it is active, spend it" one atomic step, so two requests racing
/// the same token cannot both see it active and both succeed. See ADR-0103.
/// </summary>
public sealed class ResetPasswordCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher,
    IDateTimeProvider clock,
    IRowLock rowLock,
    IAuditTrail auditTrail) : IRequestHandler<ResetPasswordCommand>
{
    public async Task Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        // Finds the row to lock; the check that decides anything happens only after the lock
        // is held, below - see RefreshCommandHandler for the same shape and why.
        var tokenId = await context.PasswordResetTokens
            .Where(token => token.Token == request.Token)
            .Select(token => (Guid?)token.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (tokenId is null)
        {
            throw new InvalidCredentialsException("This reset link is invalid, expired or has already been used.");
        }

        await using var @lock = await rowLock.OnPasswordResetTokenAsync(tokenId.Value, cancellationToken);

        var stored = await context.PasswordResetTokens
            .Include(token => token.User)
            .FirstOrDefaultAsync(token => token.Id == tokenId.Value, cancellationToken);

        if (stored is null || stored.User is null || !stored.IsActive(now))
        {
            throw new InvalidCredentialsException("This reset link is invalid, expired or has already been used.");
        }

        stored.UsedAt = now;
        stored.User.PasswordHash = passwordHasher.Hash(request.NewPassword);

        // Any other outstanding link for this account is spent along with this one - once a
        // password has actually been reset, an older email sitting in the same inbox should
        // not still work.
        var otherActiveTokens = await context.PasswordResetTokens
            .Where(token => token.UserId == stored.UserId && token.Id != stored.Id && token.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var other in otherActiveTokens)
        {
            other.UsedAt = now;
        }

        auditTrail.Record("UserPasswordReset", nameof(User), stored.UserId);

        await context.SaveChangesAsync(cancellationToken);
        await @lock.CommitAsync(cancellationToken);
    }
}
