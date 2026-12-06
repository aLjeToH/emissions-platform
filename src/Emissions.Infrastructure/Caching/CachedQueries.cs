using System.Globalization;
using Emissions.Application.Assessments;
using Emissions.Application.Common;
using Emissions.Application.References;
using Emissions.Application.Stats;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Emissions.Infrastructure.Caching;

/// <summary>Shared get-or-create with a time limit, an optional year token and a debug log of misses.</summary>
internal sealed partial class QueryCache(IMemoryCache cache, ILogger<QueryCache> logger)
{
    public async Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, IChangeToken? token, Func<Task<T>> factory)
    {
        if (cache.TryGetValue(key, out T? cached) && cached is not null)
        {
            return cached;
        }

        LogMiss(logger, key);
        var value = await factory();

        using var entry = cache.CreateEntry(key);
        entry.Value = value;
        entry.AbsoluteExpirationRelativeToNow = ttl;
        if (token is not null)
        {
            entry.AddExpirationToken(token);
        }

        return value;
    }

    public static string Key(params object?[] parts) =>
        string.Join('|', parts.Select(p => p is null ? "-" : Convert.ToString(p, CultureInfo.InvariantCulture)!.ToUpperInvariant()));

    [LoggerMessage(Level = LogLevel.Debug, Message = "Cache miss {CacheKey}")]
    private static partial void LogMiss(ILogger logger, string cacheKey);
}

/// <summary>Reference lists change only when the data warehouse is reloaded: cached for an hour.</summary>
internal sealed class CachedReferenceDataQueries(IReferenceDataQueries inner, QueryCache cache) : IReferenceDataQueries
{
    private static readonly TimeSpan Ttl = TimeSpan.FromHours(1);

    public Task<IReadOnlyList<CountryDto>> GetCountriesAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync("ref|countries", Ttl, null, () => inner.GetCountriesAsync(cancellationToken));

    public Task<IReadOnlyList<SectorDto>> GetSectorsAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync("ref|sectors", Ttl, null, () => inner.GetSectorsAsync(cancellationToken));

    public Task<IReadOnlyList<PollutantDto>> GetPollutantsAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync("ref|pollutants", Ttl, null, () => inner.GetPollutantsAsync(cancellationToken));

    public Task<IReadOnlyList<int>> GetYearsAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync("ref|years", Ttl, null, () => inner.GetYearsAsync(cancellationToken));
}

/// <summary>Dashboard statistics: 10 minutes, dropped for the year after an analysis run (ТЗ).</summary>
internal sealed class CachedStatsQueries(IStatsQueries inner, QueryCache cache, YearCacheInvalidator years) : IStatsQueries
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    public Task<IReadOnlyList<TopEmitterDto>> GetTopEmittersAsync(TopEmittersQuery query, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            QueryCache.Key("stats|top", query.Year, query.Pollutant, query.Country, query.Limit),
            Ttl,
            years.GetChangeToken(query.Year!.Value),
            () => inner.GetTopEmittersAsync(query, cancellationToken));

    public Task<IReadOnlyList<SectorShareDto>> GetSectorShareAsync(YearPollutantQuery query, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            QueryCache.Key("stats|sectors", query.Year, query.Pollutant, query.Country),
            Ttl,
            years.GetChangeToken(query.Year!.Value),
            () => inner.GetSectorShareAsync(query, cancellationToken));

    public Task<IReadOnlyList<CountryTrendPointDto>> GetCountryTrendAsync(CountryTrendQuery query, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            QueryCache.Key("stats|trend", query.Country, query.Pollutant, query.From, query.To),
            Ttl,
            years.GetChangeToken(YearCacheInvalidator.AllYears),
            () => inner.GetCountryTrendAsync(query, cancellationToken));

    public Task<IReadOnlyList<MapPointDto>> GetMapPointsAsync(YearPollutantQuery query, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            QueryCache.Key("stats|map", query.Year, query.Pollutant, query.Country),
            Ttl,
            years.GetChangeToken(query.Year!.Value),
            () => inner.GetMapPointsAsync(query, cancellationToken));
}

/// <summary>
/// The priority summary of a year is cached and dropped after an analysis run for that year.
/// Lists and details depend on many filters and are fast enough uncached.
/// </summary>
internal sealed class CachedAssessmentQueries(IAssessmentQueries inner, QueryCache cache, YearCacheInvalidator years) : IAssessmentQueries
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    public Task<PagedResult<AssessmentListItemDto>> SearchAsync(AssessmentSearchQuery query, CancellationToken cancellationToken) =>
        inner.SearchAsync(query, cancellationToken);

    public Task<AssessmentSummaryDto> GetSummaryAsync(AssessmentSummaryQuery query, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            QueryCache.Key("assessments|summary", query.Year, query.Country),
            Ttl,
            years.GetChangeToken(query.Year!.Value),
            () => inner.GetSummaryAsync(query, cancellationToken));

    public Task<AssessmentDetailsDto?> GetAsync(int facilityId, string pollutantCode, int year, CancellationToken cancellationToken) =>
        inner.GetAsync(facilityId, pollutantCode, year, cancellationToken);
}
