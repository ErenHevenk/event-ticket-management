using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Auth.Dtos;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Auth.Commands.UpdateCurrentUser;

public sealed class UpdateCurrentUserCommandHandler(
    IApplicationDbContext context, ICurrentUser currentUser, IAuditTrail auditTrail)
    : IRequestHandler<UpdateCurrentUserCommand, CurrentUserDto>
{
    public async Task<CurrentUserDto> Handle(UpdateCurrentUserCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), userId);

        var email = request.Email.Trim().ToLowerInvariant();

        if (email != user.Email)
        {
            var emailTaken = await context.Users
                .AnyAsync(other => other.Id != userId && other.Email == email, cancellationToken);

            if (emailTaken)
            {
                throw new ConflictException($"An account with the email '{email}' already exists.");
            }
        }

        user.Name = request.Name.Trim();
        user.Email = email;

        auditTrail.Record("UserProfileUpdated", nameof(User), user.Id);

        await context.SaveChangesAsync(cancellationToken);

        return new CurrentUserDto(user.Id, user.Name, user.Email, user.Role, user.CreatedDate);
    }
}
