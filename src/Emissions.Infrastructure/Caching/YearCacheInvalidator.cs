using System.Collections.Concurrent;
using Microsoft.Extensions.Primitives;

namespace Emissions.Infrastructure.Caching;

/// <summary>
/// Groups cache entries by reporting year. Each entry gets the change token of its year
/// (or of "all years" when it covers several); Invalidate(year) cancels the token and the
/// memory cache drops every entry that depends on it. Called after a successful analysis run.
/// </summary>
internal sealed class YearCacheInvalidator
{
    /// <summary>Entries that span several years (e.g. a country trend) depend on this key.</summary>
    public const int AllYears = int.MinValue;

    private readonly ConcurrentDictionary<int, CancellationTokenSource> _sources = new();

    public IChangeToken GetChangeToken(int year) =>
        new CancellationChangeToken(_sources.GetOrAdd(year, _ => new CancellationTokenSource()).Token);

    public void Invalidate(int year)
    {
        Cancel(year);
        Cancel(AllYears);
    }

    private void Cancel(int key)
    {
        // Remove first, so new entries created after this moment get a fresh token.
        if (_sources.TryRemove(key, out var source))
        {
            source.Cancel();
            source.Dispose();
        }
    }
}
