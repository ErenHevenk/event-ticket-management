using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Favourites.Dtos;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Favourites.Commands.AddFavourite;

public sealed class AddFavouriteCommandHandler(IApplicationDbContext context, ICurrentUser currentUser, IDateTimeProvider clock)
    : IRequestHandler<AddFavouriteCommand, IReadOnlyCollection<FavouriteDto>>
{
    public async Task<IReadOnlyCollection<FavouriteDto>> Handle(AddFavouriteCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var eventExists = await context.Events
            .AnyAsync(e => e.Id == request.EventId, cancellationToken);

        if (!eventExists)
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
