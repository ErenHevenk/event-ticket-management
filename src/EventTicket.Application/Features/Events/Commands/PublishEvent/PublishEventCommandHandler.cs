using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Events.Common;
using EventTicket.Application.Features.Events.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Commands.PublishEvent;

public sealed class PublishEventCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser)
    : IRequestHandler<PublishEventCommand, EventDetailDto>
{
    public async Task<EventDetailDto> Handle(PublishEventCommand request, CancellationToken cancellationToken)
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

        if (!EventRules.CanTransitionTo(@event.Status, EventStatus.Published))
        {
            throw new ConflictException($"A {@event.Status} event cannot be published.");
        }

        // The create and update validators already refuse an incoherent schedule, so this is
        // a second line rather than the first. It is cheap, and it is the check that would
        // catch a row written by a migration, a seeder or psql.
        if (!EventRules.HasCoherentSchedule(@event))
        {
            throw new ConflictException(
                "This event's dates are inconsistent. Fix them before publishing it.");
        }

        var venue = await context.Venues
            .AsNoTracking()
            .SingleAsync(v => v.Id == @event.VenueId, cancellationToken);

        // Rule 3, at the moment the rule is written about.
        if (!EventRules.FitsInVenue(@event.Capacity, venue.Capacity))
        {
            throw new ConflictException(
                $"{venue.Name} holds {venue.Capacity} people, so an event for {@event.Capacity} cannot be published there.");
        }

        // A draft does not reserve the room, so two drafts for the same evening are allowed
        // to exist. Whoever publishes first takes it, and the second one is refused here.
        var conflict = await VenueAvailability.FindConflictAsync(
            context, @event.VenueId, @event.StartDate, @event.EndDate,
            excludingEventId: @event.Id, cancellationToken);

        if (conflict is not null)
        {
            throw new ConflictException(
                $"{venue.Name} is already taken by '{conflict.Title}' from " +
                $"{conflict.StartDate:u} to {conflict.EndDate:u}.");
        }

        @event.Status = EventStatus.Published;

        await context.SaveChangesAsync(cancellationToken);

        return await context.Events
            .AsNoTracking()
            .Where(e => e.Id == @event.Id)
            .Select(EventProjections.ToDetail)
            .SingleAsync(cancellationToken);
    }
}
