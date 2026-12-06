using Emissions.Application.References;
using Microsoft.AspNetCore.Mvc;

namespace Emissions.Api.Controllers;

/// <summary>Reference lists for filters.</summary>
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public sealed class ReferencesController(IReferenceDataQueries queries) : ControllerBase
{
    /// <summary>Countries that have reporting facilities, with English names.</summary>
    [HttpGet("countries")]
    [ProducesResponseType<IReadOnlyList<CountryDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<CountryDto>> GetCountries(CancellationToken cancellationToken) =>
        await queries.GetCountriesAsync(cancellationToken);

    /// <summary>E-PRTR Annex I sectors 1..9.</summary>
    [HttpGet("sectors")]
    [ProducesResponseType<IReadOnlyList<SectorDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<SectorDto>> GetSectors(CancellationToken cancellationToken) =>
        await queries.GetSectorsAsync(cancellationToken);

    /// <summary>All pollutants present in the data.</summary>
    [HttpGet("pollutants")]
    [ProducesResponseType<IReadOnlyList<PollutantDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<PollutantDto>> GetPollutants(CancellationToken cancellationToken) =>
        await queries.GetPollutantsAsync(cancellationToken);

    /// <summary>Reporting years that have data.</summary>
    [HttpGet("years")]
    [ProducesResponseType<IReadOnlyList<int>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<int>> GetYears(CancellationToken cancellationToken) =>
        await queries.GetYearsAsync(cancellationToken);
}
