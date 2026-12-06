namespace Emissions.Application.Stats;

/// <summary>Aggregations over the fact table for the public dashboard and map.</summary>
public interface IStatsQueries
{
    /// <summary>Facilities with the largest releases of a pollutant in a year.</summary>
    Task<IReadOnlyList<TopEmitterDto>> GetTopEmittersAsync(TopEmittersQuery query, CancellationToken cancellationToken);

    /// <summary>Releases of a pollutant in a year by E-PRTR sector, with the share of the total.</summary>
    Task<IReadOnlyList<SectorShareDto>> GetSectorShareAsync(YearPollutantQuery query, CancellationToken cancellationToken);

    /// <summary>Total releases of a pollutant in a country by year.</summary>
    Task<IReadOnlyList<CountryTrendPointDto>> GetCountryTrendAsync(CountryTrendQuery query, CancellationToken cancellationToken);

    /// <summary>Facilities with coordinates and their releases of a pollutant in a year.</summary>
    Task<IReadOnlyList<MapPointDto>> GetMapPointsAsync(YearPollutantQuery query, CancellationToken cancellationToken);
}
