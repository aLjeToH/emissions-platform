using Emissions.Application.Stats;
using Microsoft.AspNetCore.Mvc;

namespace Emissions.Api.Controllers;

/// <summary>Public dashboard statistics. Quantities are releases to air, water and land, in kilograms.</summary>
[ApiController]
[Route("api/v1/stats")]
[Produces("application/json")]
public sealed class StatsController(IStatsQueries queries) : ControllerBase
{
    /// <summary>Top-N facilities by releases of a pollutant in a year (optionally in one country).</summary>
    [HttpGet("top-emitters")]
    [ProducesResponseType<IReadOnlyList<TopEmitterDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IReadOnlyList<TopEmitterDto>> GetTopEmitters(
        [FromQuery] TopEmittersQuery query,
        CancellationToken cancellationToken) =>
        await queries.GetTopEmittersAsync(query, cancellationToken);

    /// <summary>Contribution of each sector to releases of a pollutant in a year.</summary>
    [HttpGet("sector-share")]
    [ProducesResponseType<IReadOnlyList<SectorShareDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IReadOnlyList<SectorShareDto>> GetSectorShare(
        [FromQuery] YearPollutantQuery query,
        CancellationToken cancellationToken) =>
        await queries.GetSectorShareAsync(query, cancellationToken);

    /// <summary>Total releases of a pollutant in a country by year.</summary>
    [HttpGet("country-trend")]
    [ProducesResponseType<IReadOnlyList<CountryTrendPointDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IReadOnlyList<CountryTrendPointDto>> GetCountryTrend(
        [FromQuery] CountryTrendQuery query,
        CancellationToken cancellationToken) =>
        await queries.GetCountryTrendAsync(query, cancellationToken);

    /// <summary>Map points: facilities with coordinates and their releases of a pollutant in a year.</summary>
    [HttpGet("map")]
    [ProducesResponseType<IReadOnlyList<MapPointDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IReadOnlyList<MapPointDto>> GetMap(
        [FromQuery] YearPollutantQuery query,
        CancellationToken cancellationToken) =>
        await queries.GetMapPointsAsync(query, cancellationToken);
}
