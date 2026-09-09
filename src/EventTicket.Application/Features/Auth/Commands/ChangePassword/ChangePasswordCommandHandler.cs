using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Auth.Commands.ChangePassword;

/// <summary>
/// Verifies the caller's current password before accepting a new one - the access token
/// alone proves who is asking, not that they still know the password, which is what this
/// guards. A stolen but still-valid token cannot silently lock the real owner out.
///
/// Changing the password also ends every session the account has, including the caller's own
/// - see the revocation below.
/// </summary>
public sealed class ChangePasswordCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    IDateTimeProvider clock,
    IAuditTrail auditTrail) : IRequestHandler<ChangePasswordCommand>
{
    public async Task Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), userId);

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new InvalidCredentialsException("The current password is incorrect.");
        }

        user.PasswordHash = passwordHasher.Hash(request.NewPassword);

        // The whole point of this screen is "somebody else is holding my session". A new hash
        // alone does nothing about that: refresh tokens are not derived from the password, so
        // an existing one keeps rotating into fresh access tokens indefinitely (ADR-0100). So
        // every live token for this account is revoked here, in the same transaction.
        //
        // The caller's own is revoked with the rest, deliberately. Sparing "the current one"
        // would mean deciding that the session doing the asking is the legitimate one, which
        // is exactly what is in doubt at the moment somebody reaches for this. The client
        // signs out on success rather than discovering it at its next refresh.
        //
        // Loaded and looped rather than ExecuteUpdateAsync: the in-memory provider cannot run
        // that, and it would take every test in this class red for a reason that has nothing
        // to do with the behaviour - docs/TESTING.md, trap 2.
        var liveTokens = await context.RefreshTokens
            .Where(token => token.UserId == userId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in liveTokens)
        {
            token.RevokedAt = clock.UtcNow;
        }

        auditTrail.Record("UserPasswordChanged", nameof(User), user.Id);

        await context.SaveChangesAsync(cancellationToken);
    }
}
