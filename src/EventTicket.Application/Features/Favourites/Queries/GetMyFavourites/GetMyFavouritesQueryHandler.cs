using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Favourites.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Favourites.Queries.GetMyFavourites;

public sealed class GetMyFavouritesQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IRequestHandler<GetMyFavouritesQuery, IReadOnlyCollection<FavouriteDto>>
{
    public Task<IReadOnlyCollection<FavouriteDto>> Handle(
        GetMyFavouritesQuery request, CancellationToken cancellationToken) =>
        FavouritesReader.ReadAsync(context, currentUser.RequireUserId(), cancellationToken);
}
