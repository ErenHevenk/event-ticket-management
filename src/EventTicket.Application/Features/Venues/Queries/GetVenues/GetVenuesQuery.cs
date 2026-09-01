using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Venues.Dtos;
using MediatR;

namespace EventTicket.Application.Features.Venues.Queries.GetVenues;

/// <summary>
/// The venue list, alphabetical. Readable by any signed-in user: an organizer needs it to
/// fill the venue selector on the event form.
/// </summary>
/// <param name="Search">Matches name or address, ignoring case. Null lists everything.</param>
public sealed record GetVenuesQuery(
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<VenueDto>>;
