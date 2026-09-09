using EventTicket.Application.Features.Favourites.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Favourites.Queries.GetMyFavourites;

/// <summary>Every event the caller has favourited, most recently favourited first.</summary>
public sealed record GetMyFavouritesQuery : IRequest<IReadOnlyCollection<FavouriteDto>>;
