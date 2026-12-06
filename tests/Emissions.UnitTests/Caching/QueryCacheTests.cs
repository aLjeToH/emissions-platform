using Emissions.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Emissions.UnitTests.Caching;

public sealed class QueryCacheTests : IDisposable
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    private readonly MemoryCache _memory = new(new MemoryCacheOptions());
    private readonly QueryCache _cache;
    private readonly YearCacheInvalidator _years = new();
    private int _calls;

    public QueryCacheTests() => _cache = new QueryCache(_memory, NullLogger<QueryCache>.Instance);

    public void Dispose() => _memory.Dispose();

    private Task<int> Load(string key, int year) =>
        _cache.GetOrCreateAsync(key, Ttl, _years.GetChangeToken(year), () => Task.FromResult(Interlocked.Increment(ref _calls)));

    [Fact]
    public async Task Second_call_is_served_from_the_cache()
    {
        var first = await Load("a", 2022);
        var second = await Load("a", 2022);

        Assert.Equal(first, second);
        Assert.Equal(1, _calls);
    }

    [Fact]
    public async Task Invalidating_a_year_drops_only_that_year()
    {
        await Load("2022", 2022);
        await Load("2021", 2021);

        _years.Invalidate(2022);
        await Load("2022", 2022);
        await Load("2021", 2021);

        Assert.Equal(3, _calls); // 2022 loaded again, 2021 still cached
    }

    [Fact]
    public async Task Invalidating_any_year_drops_entries_that_span_all_years()
    {
        await Load("trend", YearCacheInvalidator.AllYears);

        _years.Invalidate(2020);
        await Load("trend", YearCacheInvalidator.AllYears);

        Assert.Equal(2, _calls);
    }

    [Fact]
    public async Task Entries_created_after_invalidation_stay_cached()
    {
        await Load("2022", 2022);
        _years.Invalidate(2022);

        await Load("2022", 2022);
        await Load("2022", 2022);

        Assert.Equal(2, _calls);
    }

    [Fact]
    public void Keys_are_case_insensitive_and_mark_missing_values()
    {
        Assert.Equal(QueryCache.Key("stats", 2022, "nox", null), QueryCache.Key("stats", 2022, "NOX", null));
        Assert.Equal("STATS|2022|NOX|-", QueryCache.Key("stats", 2022, "nox", null));
    }
}
