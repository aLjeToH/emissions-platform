using Emissions.Application.Common;
using Emissions.Application.Facilities;
using Microsoft.AspNetCore.Mvc;

namespace Emissions.Api.Controllers;

/// <summary>Facility search, facility card and emission dynamics.</summary>
[ApiController]
[Route("api/v1/facilities")]
[Produces("application/json")]
public sealed class FacilitiesController(IFacilityQueries queries) : ControllerBase
{
    /// <summary>Searches facilities by name or INSPIRE id, with filters, paging and sorting.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<FacilityListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<FacilityListItemDto>> Search(
        [FromQuery] FacilitySearchQuery query,
        CancellationToken cancellationToken) =>
        await queries.SearchAsync(query, cancellationToken);

    /// <summary>Facility card: name, location, sector, activity, NACE code and cluster.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<FacilityDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FacilityDetailsDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var facility = await queries.GetByIdAsync(id, cancellationToken);
        return facility is null ? NotFound() : facility;
    }

    /// <summary>Yearly emissions of the facility per pollutant, in kilograms.</summary>
    [HttpGet("{id:int}/emissions")]
    [ProducesResponseType<IReadOnlyList<EmissionPointDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<EmissionPointDto>>> GetEmissions(
        int id,
        [FromQuery] FacilityEmissionsQuery query,
        CancellationToken cancellationToken)
    {
        var emissions = await queries.GetEmissionsAsync(id, query, cancellationToken);
        return emissions is null ? NotFound() : Ok(emissions);
    }
}
