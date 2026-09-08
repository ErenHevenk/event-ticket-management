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

namespace EventTicket.Application.Features.Events.Commands.RejectEvent;

public sealed class RejectEventCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IAuditTrail auditTrail,
    IEmailSender emailSender)
    : IRequestHandler<RejectEventCommand, EventDetailDto>
{
    public async Task<EventDetailDto> Handle(RejectEventCommand request, CancellationToken cancellationToken)
    {
        currentUser.RequireUserId();

        var @event = await context.Events
            .SingleOrDefaultAsync(e => e.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.Id);

        if (currentUser.Role is not UserRole.Admin)
        {
            throw new ForbiddenAccessException("Only an Admin can reject an event.");
        }

        if (!EventRules.CanTransitionTo(@event.Status, EventStatus.Draft))
        {
            throw new ConflictException($"A {@event.Status} event cannot be rejected.");
        }

        @event.Status = EventStatus.Draft;
        @event.RejectionReason = request.Reason.Trim();

        auditTrail.Record("EventRejected", nameof(Event), @event.Id);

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

        await emailSender.SendAsync(
            new EmailMessage(
                organizer.Email,
                $"\"{@event.Title}\" was sent back",
                $"""
                 Hi {organizer.Name},

                 Your event "{@event.Title}" was sent back to draft so you can fix it and submit it again.

                 The reason:

                 {@event.RejectionReason}
                 """),
            cancellationToken);
    }
}
