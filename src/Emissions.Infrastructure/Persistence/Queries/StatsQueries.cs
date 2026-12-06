using Dapper;
using Emissions.Application.Stats;
using Emissions.Domain.Reference;
using Emissions.Infrastructure.Persistence.Sql;

namespace Emissions.Infrastructure.Persistence.Queries;

/// <summary>
/// Dashboard aggregations with Dapper: hand-written SQL over the 635k-row fact table,
/// so the query plan is under our control. All values are passed as parameters.
/// </summary>
internal sealed class StatsQueries(SqlConnectionFactory connections) : IStatsQueries
{
    /// <summary>
    /// Releases (air, water, land; no waste-water transfers) of one pollutant in one year, per facility.
    /// Aggregating by key first and joining names afterwards keeps the GROUP BY small.
    /// </summary>
    private const string FacilityReleasesCte = """
        WITH rel AS (
            SELECT fp.Facility_SK, SUM(fp.Quantity_KG) AS ReleaseKg
            FROM dbo.Fact_Pollutant_Releases fp
            JOIN dbo.Dim_Medium    m ON m.Medium_SK    = fp.Medium_SK AND m.FlowType = N'Release'
            JOIN dbo.Dim_Date      d ON d.Date_SK      = fp.Date_SK
            JOIN dbo.Dim_Pollutant p ON p.Pollutant_SK = fp.Pollutant_SK
            WHERE d.[Year] = @Year AND p.PollutantCode = @Pollutant
            GROUP BY fp.Facility_SK
            HAVING SUM(fp.Quantity_KG) > 0
        )
        """;

    public async Task<IReadOnlyList<TopEmitterDto>> GetTopEmittersAsync(TopEmittersQuery query, CancellationToken cancellationToken)
    {
        const string sql = FacilityReleasesCte + """
            SELECT TOP (@Limit)
                   rel.Facility_SK AS FacilityId, f.FacilityName, s.CountryCode, a.SectorCode, rel.ReleaseKg
            FROM rel
            JOIN dbo.Dim_Facility f ON f.Facility_SK = rel.Facility_SK
            JOIN dbo.Dim_Site     s ON s.Site_SK     = f.Site_SK
            JOIN dbo.Dim_Activity a ON a.Activity_SK = f.Activity_SK
            WHERE (@Country IS NULL OR s.CountryCode = @Country)
            ORDER BY rel.ReleaseKg DESC, rel.Facility_SK
            OPTION (RECOMPILE);
            """;

        var rows = await QueryAsync<TopEmitterRow>(sql, new { query.Year, query.Pollutant, query.Country, query.Limit }, cancellationToken);

        return rows
            .Select((r, index) => new TopEmitterDto(
                index + 1,
                r.FacilityId,
                r.FacilityName,
                r.CountryCode,
                r.CountryCode is null ? null : Countries.GetName(r.CountryCode),
                r.SectorCode,
                r.ReleaseKg))
            .ToList();
    }

    public async Task<IReadOnlyList<SectorShareDto>> GetSectorShareAsync(YearPollutantQuery query, CancellationToken cancellationToken)
    {
        const string sql = FacilityReleasesCte + """
            , bySector AS (
                SELECT a.SectorCode, a.SectorName, SUM(rel.ReleaseKg) AS ReleaseKg
                FROM rel
                JOIN dbo.Dim_Facility f ON f.Facility_SK = rel.Facility_SK
                JOIN dbo.Dim_Site     s ON s.Site_SK     = f.Site_SK
                JOIN dbo.Dim_Activity a ON a.Activity_SK = f.Activity_SK
                WHERE (@Country IS NULL OR s.CountryCode = @Country)
                GROUP BY a.SectorCode, a.SectorName
            )
            SELECT SectorCode, SectorName, ReleaseKg,
                   ReleaseKg * 100.0 / NULLIF(SUM(ReleaseKg) OVER (), 0) AS SharePercent
            FROM bySector
            ORDER BY ReleaseKg DESC
            OPTION (RECOMPILE);
            """;

        var rows = await QueryAsync<SectorShareRow>(sql, new { query.Year, query.Pollutant, query.Country }, cancellationToken);
        return rows.Select(r => new SectorShareDto(r.SectorCode, r.SectorName, r.ReleaseKg, r.SharePercent ?? 0)).ToList();
    }

    public async Task<IReadOnlyList<CountryTrendPointDto>> GetCountryTrendAsync(CountryTrendQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT d.[Year],
                   SUM(fp.Quantity_KG)            AS ReleaseKg,
                   COUNT(DISTINCT fp.Facility_SK) AS FacilityCount
            FROM dbo.Fact_Pollutant_Releases fp
            JOIN dbo.Dim_Medium    m ON m.Medium_SK    = fp.Medium_SK AND m.FlowType = N'Release'
            JOIN dbo.Dim_Date      d ON d.Date_SK      = fp.Date_SK
            JOIN dbo.Dim_Pollutant p ON p.Pollutant_SK = fp.Pollutant_SK
            JOIN dbo.Dim_Facility  f ON f.Facility_SK  = fp.Facility_SK
            JOIN dbo.Dim_Site      s ON s.Site_SK      = f.Site_SK
            WHERE s.CountryCode = @Country
              AND p.PollutantCode = @Pollutant
              AND (@From IS NULL OR d.[Year] >= @From)
              AND (@To   IS NULL OR d.[Year] <= @To)
            GROUP BY d.[Year]
            ORDER BY d.[Year]
            OPTION (RECOMPILE);
            """;

        var rows = await QueryAsync<CountryTrendRow>(sql, new { query.Country, query.Pollutant, query.From, query.To }, cancellationToken);
        return rows.Select(r => new CountryTrendPointDto(r.Year, r.ReleaseKg ?? 0, r.FacilityCount)).ToList();
    }

    public async Task<IReadOnlyList<MapPointDto>> GetMapPointsAsync(YearPollutantQuery query, CancellationToken cancellationToken)
    {
        const string sql = FacilityReleasesCte + """
            SELECT rel.Facility_SK AS FacilityId, f.FacilityName, s.CountryCode,
                   s.Coordinates_Lat AS Latitude, s.Coordinates_Lon AS Longitude, rel.ReleaseKg
            FROM rel
            JOIN dbo.Dim_Facility f ON f.Facility_SK = rel.Facility_SK
            JOIN dbo.Dim_Site     s ON s.Site_SK     = f.Site_SK
            WHERE s.Coordinates_Lat IS NOT NULL AND s.Coordinates_Lon IS NOT NULL
              AND (@Country IS NULL OR s.CountryCode = @Country)
            ORDER BY rel.ReleaseKg DESC
            OPTION (RECOMPILE);
            """;

        var rows = await QueryAsync<MapPointRow>(sql, new { query.Year, query.Pollutant, query.Country }, cancellationToken);
        return rows
            .Select(r => new MapPointDto(r.FacilityId, r.FacilityName, r.CountryCode, r.Latitude, r.Longitude, r.ReleaseKg))
            .ToList();
    }

    private async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object parameters, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        var command = new CommandDefinition(sql, parameters, commandTimeout: 30, cancellationToken: cancellationToken);
        return (await connection.QueryAsync<T>(command)).AsList();
    }

    // Row types for Dapper: column names match property names.
    private sealed class TopEmitterRow
    {
        public int FacilityId { get; init; }
        public string? FacilityName { get; init; }
        public string? CountryCode { get; init; }
        public string SectorCode { get; init; } = string.Empty;
        public double ReleaseKg { get; init; }
    }

    private sealed class SectorShareRow
    {
        public string SectorCode { get; init; } = string.Empty;
        public string SectorName { get; init; } = string.Empty;
        public double ReleaseKg { get; init; }
        public double? SharePercent { get; init; }
    }

    private sealed class CountryTrendRow
    {
        public int Year { get; init; }
        public double? ReleaseKg { get; init; }
        public int FacilityCount { get; init; }
    }

    private sealed class MapPointRow
    {
        public int FacilityId { get; init; }
        public string? FacilityName { get; init; }
        public string? CountryCode { get; init; }
        public double Latitude { get; init; }
        public double Longitude { get; init; }
        public double ReleaseKg { get; init; }
    }
}
