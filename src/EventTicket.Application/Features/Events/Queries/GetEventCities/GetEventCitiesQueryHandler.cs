using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Cities.Dtos;
using EventTicket.Domain.Enums;
using EventTicket.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace EventTicket.Application.Features.Events.Queries.GetEventCities;

/// <summary>
/// The provinces that have an event a participant may see - what the events list's city
/// filter offers.
///
/// <para>
/// It exists because the filter used to be built from the venue list, and a venue list is a
/// different question: it is the admin's catalogue, it includes rooms nothing is booked in,
/// and reading it needs an account. Asking about published events instead answers the
/// question the filter actually asks, and exposes strictly less - a city name that already
/// appears on an event anybody can open.
/// </para>
/// </summary>
public sealed class GetEventCitiesQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetEventCitiesQuery, IReadOnlyList<CityDto>>
{
    public async Task<IReadOnlyList<CityDto>> Handle(
        GetEventCitiesQuery request,
        CancellationToken cancellationToken)
    {
        // Rule 1, the same line GetPublicEventsQueryHandler opens with and for the same reason:
        // EventRules.IsVisibleToParticipants cannot be translated to SQL, so it is spelled out.
        //
        // Getting this wrong here would be quieter than getting it wrong there. A draft does not
        // appear in the list, but its city appearing in the filter says somebody is running
        // something in Isparta - a fact about an event that is supposed not to exist yet. A
        // handler test walks every status and fails if these two ever disagree.
        var names = await context.Events
            .AsNoTracking()
            .Where(e => e.Status != EventStatus.Draft
                && e.Status != EventStatus.PendingApproval
                && e.Status != EventStatus.Cancelled)
            .Select(e => e.Venue!.City)
            .Distinct()
            .ToListAsync(cancellationToken);

        // Matched by name, and no lower-casing anywhere near it. The column holds one of the 81
        // canonical spellings because a foreign key says so (ADR-0210), so the names are already
        // equal or they are not - and folding them would be the one thing that could break it:
        // "ISPARTA".ToLower() is "ısparta" in tr-TR, and "İstanbul".ToLowerInvariant() is not
        // "istanbul" but i + U+0307.
        var wanted = names.ToHashSet(StringComparer.Ordinal);

        // Answered in the canonical list's own order, exactly like GET /api/cities, so the two
        // reads that feed the same pickers cannot disagree. That order is a property of the list
        // rather than a presentation choice; display order is the caller's, and the events list
        // sorts with Turkish collation, which is where the language is actually known. Ordering
        // here as well would put one decision in two places.
        return
        [
            .. TurkiyeProvinces.All
                .Where(province => wanted.Contains(province.Name))
                .Select(province => new CityDto(province.Ordinal, province.Name, province.Slug))
        ];
    }
}
