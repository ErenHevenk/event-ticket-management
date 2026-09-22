using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Organizers.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicket.Application.Features.Organizers.Commands.ApproveOrganizer;

public sealed class ApproveOrganizerCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IAuditTrail auditTrail,
    IEmailSender emailSender,
    ILogger<ApproveOrganizerCommandHandler> logger)
    : IRequestHandler<ApproveOrganizerCommand, OrganizerListItemDto>
{
    public async Task<OrganizerListItemDto> Handle(
        ApproveOrganizerCommand request, CancellationToken cancellationToken)
    {
        currentUser.RequireUserId();

        if (currentUser.Role is not UserRole.Admin)
        {
            throw new ForbiddenAccessException("Only an Admin can approve an organizer.");
        }

        var user = await context.Users
            .SingleOrDefaultAsync(u => u.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(User), request.Id);

        if (user.Role is not UserRole.Organizer)
        {
            throw new ForbiddenAccessException("Only an Organizer account can be approved.");
        }

        // Idempotent: approving an already-approved organizer is a no-op, not an error - the
        // same idea LogoutCommandHandler applies to revoking a token twice.
        if (!user.IsApproved)
        {
            user.IsApproved = true;

            auditTrail.Record("OrganizerApproved", nameof(User), user.Id);

            await context.SaveChangesAsync(cancellationToken);
            await TellOrganizerAsync(user, cancellationToken);
        }

        return new OrganizerListItemDto(
            user.Id, user.Name, user.OrganizationName, user.Email, user.Phone, user.CreatedDate, user.IsApproved);
    }

    private async Task TellOrganizerAsync(User organizer, CancellationToken cancellationToken)
    {
        try
        {
            await emailSender.SendAsync(
                new EmailMessage(
                    organizer.Email,
                    "Your organizer account has been approved",
                    $"""
                     Hi {organizer.Name},

                     Your organizer account has been approved. You can now submit events for
                     approval.
                     """),
                cancellationToken);
        }
        catch (Exception exception)
        {
            // The decision already committed - a dead transport must not fail the approval
            // itself (ADR-0017's principle: a notification about committed work cannot fail
            // the work).
            logger.LogWarning(
                exception,
                "Could not tell organizer {UserId} that their account was approved; the decision itself succeeded.",
                organizer.Id);
        }
    }
}
