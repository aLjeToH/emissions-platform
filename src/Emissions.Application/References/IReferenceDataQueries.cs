namespace Emissions.Application.References;

/// <summary>Read-only queries for the filter lists (countries, sectors, pollutants, years).</summary>
public interface IReferenceDataQueries
{
    Task<IReadOnlyList<CountryDto>> GetCountriesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SectorDto>> GetSectorsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<PollutantDto>> GetPollutantsAsync(CancellationToken cancellationToken);

    /// <summary>Reporting years that have data in the fact table, ascending.</summary>
    Task<IReadOnlyList<int>> GetYearsAsync(CancellationToken cancellationToken);
}
