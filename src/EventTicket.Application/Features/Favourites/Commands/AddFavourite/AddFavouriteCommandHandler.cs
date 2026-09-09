using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Favourites.Dtos;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Favourites.Commands.AddFavourite;

public sealed class AddFavouriteCommandHandler(IApplicationDbContext context, ICurrentUser currentUser, IDateTimeProvider clock)
    : IRequestHandler<AddFavouriteCommand, IReadOnlyCollection<FavouriteDto>>
{
    public async Task<IReadOnlyCollection<FavouriteDto>> Handle(AddFavouriteCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var status = await context.Events
            .Where(e => e.Id == request.EventId)
            .Select(e => (EventStatus?)e.Status)
            .SingleOrDefaultAsync(cancellationToken);

        // Rule 1, the same 404 GetEventByIdQueryHandler and GetPublicEventsQueryHandler give a
        // draft: this endpoint is Participant-only (FavouritesController), and a participant is
        // never the organizer of what they are refused, so there is no CanBeManagedBy carve-out
        // to make here - unlike the detail read, nobody calling this could ever be let through.
        //
        // The reader side never needs this same check: CanTransitionTo has no edge back from a
        // visible status to Draft or PendingApproval, so a favourite that was legal when it was
        // made cannot go on to hide something from its own owner. That stops being true the day
        // such an edge is added - CanTransitionTo is the one place to look.
        if (status is null || !EventRules.IsVisibleToParticipants(status.Value))
        {
            throw new NotFoundException(nameof(Event), request.EventId);
        }

        var alreadyFavourited = await context.Favourites
            .AnyAsync(favourite => favourite.EventId == request.EventId && favourite.UserId == userId, cancellationToken);

        if (alreadyFavourited)
        {
            throw new ConflictException("This event is already one of your favourites.");
        }

        context.Favourites.Add(new Favourite
        {
            EventId = request.EventId,
            UserId = userId,
            CreatedDate = clock.UtcNow,
        });

        await context.SaveChangesAsync(cancellationToken);

        return await FavouritesReader.ReadAsync(context, userId, cancellationToken);
    }
}
