using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Venues.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Venues.Queries.GetVenues;

public sealed class GetVenuesQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetVenuesQuery, PagedResult<VenueDto>>
{
    public async Task<PagedResult<VenueDto>> Handle(
        GetVenuesQuery request,
        CancellationToken cancellationToken)
    {
        var query = context.Venues.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // The two sides of this comparison are lowercased by two different things, and
            // they have to be told apart.
            //
            // This line runs in .NET, on the server's culture. Under tr-TR "ISTANBUL"
            // lowercases to "ıstanbul" with a dotless i, which then matches nothing at all -
            // the same family of bug ADR-0012 records for validation messages. Invariant
            // here, always.
            var term = request.Search.Trim().ToLowerInvariant();

            // The column side never runs in .NET: EF translates it to the database's own
            // lower(), which does not have a culture. ToLowerInvariant is deliberately not
            // used here, because it has no SQL translation.
            query = query.Where(venue =>
                venue.Name.ToLower().Contains(term) || venue.Address.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(venue => venue.Name)
            .ThenBy(venue => venue.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(venue => new VenueDto(venue.Id, venue.Name, venue.Address, venue.City, venue.Capacity))
            .ToListAsync(cancellationToken);

        return new PagedResult<VenueDto>(items, request.Page, request.PageSize, totalCount);
    }
}
