using EventTicket.Application.Features.Cities.Dtos;
using EventTicket.Application.Features.Cities.Queries.GetCities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTicket.API.Controllers;

/// <summary>
/// The 81 provinces of Türkiye. Reference data the product ships, so there is nothing here
/// but a read: no screen adds a city, and nobody may (ADR-0210).
///
/// That read is open to anonymous callers. It is the events list's city filter, and a
/// catalogue anybody can read but nobody can narrow is only half a front door. The list is
/// the Interior Ministry's and is identical for every caller, so there is nothing in it to
/// keep behind a token.
/// </summary>
[Authorize]
[Route("api/cities")]
public sealed class CitiesController : ApiControllerBase
{
    /// <summary>
    /// Every province, in plate-code order. Not paged - it fills a picker, and it is 81 rows.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<CityDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CityDto>>> GetAll(CancellationToken cancellationToken)
    {
        var cities = await Sender.Send(new GetCitiesQuery(), cancellationToken);

        return Ok(cities);
    }
}
