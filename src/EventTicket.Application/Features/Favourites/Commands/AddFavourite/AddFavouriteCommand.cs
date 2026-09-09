using EventTicket.Application.Features.Favourites.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Favourites.Commands.AddFavourite;

/// <summary>
/// Marks one event as a favourite of the caller. Favouriting is not registering (#106): it
/// checks nothing about the event's window, capacity or status - a draft, a full event, one
/// that has already happened, all favourite the same way. The participant account is always
/// taken from the bearer token, never from the body.
///
/// Answers with the caller's whole favourites list, the same choice <c>CartApiService</c>'s own
/// commands already made and for the same reason: a screen holding this list can simply replace
/// what it has rather than reconcile a delta against it, and needs no second request to know
/// whether the add actually landed.
/// </summary>
public sealed record AddFavouriteCommand(Guid EventId) : IRequest<IReadOnlyCollection<FavouriteDto>>;
