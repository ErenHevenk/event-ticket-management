using EventTicket.Application.Features.Cities.Dtos;
using EventTicket.Domain.Rules;
using MediatR;

namespace EventTicket.Application.Features.Cities.Queries.GetCities;

/// <summary>
/// Answers from <see cref="TurkiyeProvinces"/> rather than from the table.
///
/// Both hold the list and the table is seeded from this one, so either would answer correctly
/// - but this is the copy the validator compares against, and answering from the same place it
/// does means a picker can never offer a value the validator would then refuse. The table's
/// job is the foreign key; a test pins the two together (ADR-0210).
/// </summary>
public sealed class GetCitiesQueryHandler : IRequestHandler<GetCitiesQuery, IReadOnlyList<CityDto>>
{
    private static readonly IReadOnlyList<CityDto> Cities =
    [
        .. TurkiyeProvinces.All.Select(province =>
            new CityDto(province.PlateCode, province.Name, province.Slug))
    ];

    public Task<IReadOnlyList<CityDto>> Handle(
        GetCitiesQuery request,
        CancellationToken cancellationToken) => Task.FromResult(Cities);
}
