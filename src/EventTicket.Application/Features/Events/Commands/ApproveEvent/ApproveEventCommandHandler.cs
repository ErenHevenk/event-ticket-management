using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTicket.Application.Features.Events.Commands.ApproveEvent;

public sealed class ApproveEventCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IAuditTrail auditTrail,
    IEmailSender emailSender,
    ILogger<ApproveEventCommandHandler> logger)
    : IRequestHandler<ApproveEventCommand, EventDetailDto>
{
    public async Task<EventDetailDto> Handle(ApproveEventCommand request, CancellationToken cancellationToken)
    {
        currentUser.RequireUserId();

        var @event = await context.Events
            .SingleOrDefaultAsync(e => e.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.Id);

        // Admin only, not Rule 11. An organizer who submitted this event still cannot let
        // it through themselves - that is the whole of ADR-0016.
        if (currentUser.Role is not UserRole.Admin)
        {
            throw new ForbiddenAccessException("Only an Admin can approve an event.");
        }

        if (!EventRules.CanTransitionTo(@event.Status, EventStatus.Published))
        {
            throw new ConflictException($"A {@event.Status} event cannot be approved.");
        }

        @event.Status = EventStatus.Published;

        // A leftover reason would describe a state this event is no longer in.
        @event.RejectionReason = null;

        auditTrail.Record("EventApproved", nameof(Event), @event.Id);

        await context.SaveChangesAsync(cancellationToken);

        await TellOrganizerAsync(@event, cancellationToken);

        return await context.Events
            .AsNoTracking()
            .Where(e => e.Id == @event.Id)
            .Select(EventProjections.ToDetail)
            .SingleAsync(cancellationToken);
    }

    private async Task TellOrganizerAsync(Event @event, CancellationToken cancellationToken)
    {
        var organizer = await context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == @event.OrganizerId, cancellationToken);

        if (organizer is null)
        {
            return;
        }

        try
        {
            await emailSender.SendAsync(
                new EmailMessage(
                    organizer.Email,
                    $"\"{@event.Title}\" has been approved",
                    $"""
                     Hi {organizer.Name},

                     Your event "{@event.Title}" has been approved. It is now public.
                     """),
                cancellationToken);
        }
        catch (Exception exception)
        {
            // The decision already committed. A dead transport must not 500 the Admin,
            // skip AuditLoggingBehavior's EventApproved row, and turn a retry into 409
            // (ADR-0017: a notification about committed work cannot fail the work).
            logger.LogWarning(
                exception,
                "Could not tell the organizer that event {EventId} was approved; the decision itself succeeded.",
                @event.Id);
        }
    }
}
