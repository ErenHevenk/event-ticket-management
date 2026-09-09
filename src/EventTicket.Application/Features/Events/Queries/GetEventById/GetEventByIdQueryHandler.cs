using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Queries.GetEventById;

public sealed class GetEventByIdQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<GetEventByIdQuery, EventDetailDto>
{
    public async Task<EventDetailDto> Handle(GetEventByIdQuery request, CancellationToken cancellationToken)
    {
        var @event = await context.Events
            .AsNoTracking()
            .Where(e => e.Id == request.Id)
            .Select(EventProjections.ToDetail)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Event), request.Id);

        // Rule 1. The draft belongs to its organizer until they publish it, and to everybody
        // else it does not exist - hence the same 404 an unknown id gets, not a 403.
        //
        // An anonymous caller takes that same 404, which is why the user id is read as a
        // nullable here rather than through RequireUserId(). RequireUserId() throws, and the
        // exception handler turns that into a 401 - so a draft id would answer 401 while an
        // unknown id answered 404, and the difference between the two codes is a confirmation
        // that the draft exists. That is the leak this rule is written to prevent, so every
        // caller who may not manage the event leaves by one door.
        if (!EventRules.IsVisibleToParticipants(@event.Status))
        {
            if (currentUser.UserId is not { } userId
                || currentUser.Role is not { } role
                || !EventRules.CanBeManagedBy(@event.OrganizerId, userId, role))
            {
                throw new NotFoundException(nameof(Event), request.Id);
            }
        }

        return @event;
    }
}
