using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Commands.ChangeEventStatus;

public sealed class ChangeEventStatusCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<ChangeEventStatusCommand, EventDetailDto>
{
    public async Task<EventDetailDto> Handle(
        ChangeEventStatusCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var @event = await context.Events
            .SingleOrDefaultAsync(e => e.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.Id);

        // Rule 11.
        if (currentUser.Role is not { } role || !EventRules.CanBeManagedBy(@event, userId, role))
        {
            throw new ForbiddenAccessException("You can only manage your own events.");
        }

        if (!EventRules.CanTransitionTo(@event.Status, request.TargetStatus))
        {
            throw new ConflictException(
                $"A {@event.Status} event cannot become {request.TargetStatus}.");
        }

        @event.Status = request.TargetStatus;

        await context.SaveChangesAsync(cancellationToken);

        return await context.Events
            .AsNoTracking()
            .Where(e => e.Id == @event.Id)
            .Select(EventProjections.ToDetail)
            .SingleAsync(cancellationToken);
    }
}
