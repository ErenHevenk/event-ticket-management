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
/// </summary>
public sealed class ChangePasswordCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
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

        auditTrail.Record("UserPasswordChanged", nameof(User), user.Id);

        await context.SaveChangesAsync(cancellationToken);
    }
}
