using EventTicket.Application.Features.Favourites.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Favourites.Commands.RemoveFavourite;

/// <summary>
/// Un-favourites one event, for the caller alone. Answers with the caller's whole favourites
/// list afterwards, matching <c>AddFavouriteCommand</c>'s own reasoning.
/// </summary>
public sealed record RemoveFavouriteCommand(Guid EventId) : IRequest<IReadOnlyCollection<FavouriteDto>>;
