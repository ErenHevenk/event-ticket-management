using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Favourites.Dtos;
using EventTicket.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Favourites.Commands.RemoveFavourite;

public sealed class RemoveFavouriteCommandHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<RemoveFavouriteCommand, IReadOnlyCollection<FavouriteDto>>
{
    public async Task<IReadOnlyCollection<FavouriteDto>> Handle(RemoveFavouriteCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();

        var favourite = await context.Favourites
            .SingleOrDefaultAsync(
                favourite => favourite.EventId == request.EventId && favourite.UserId == userId,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Favourite), request.EventId);

        context.Favourites.Remove(favourite);
        await context.SaveChangesAsync(cancellationToken);

        return await FavouritesReader.ReadAsync(context, userId, cancellationToken);
    }
}
