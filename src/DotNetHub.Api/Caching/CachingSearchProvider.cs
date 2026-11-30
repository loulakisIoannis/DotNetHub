using DotNetHub.Api.Providers;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Caching;

// Caches a provider's results per query. Only successful results are stored:
// when the provider throws, nothing is cached and the next request calls it again.
// Each success is also kept longer as "last good" results, returned as stale when the provider fails.
public sealed class CachingSearchProvider : ISearchProvider
{
    private static readonly HybridCacheEntryOptions ReadOnlyEntryOptions = new HybridCacheEntryOptions
    {
        Flags = HybridCacheEntryFlags.DisableUnderlyingData
              | HybridCacheEntryFlags.DisableLocalCacheWrite
              | HybridCacheEntryFlags.DisableDistributedCacheWrite,
    };

    private readonly ISearchProvider _inner;
    private readonly HybridCache _cache;
    private readonly HybridCacheEntryOptions _entryOptions;
    private readonly HybridCacheEntryOptions _staleEntryOptions;
    private readonly ILogger<CachingSearchProvider> _logger;

    public CachingSearchProvider(ISearchProvider inner, HybridCache cache, IOptions<SearchCacheOptions> options, ILogger<CachingSearchProvider> logger)
    {
        _inner = inner;
        _cache = cache;
        _logger = logger;
        _entryOptions = new HybridCacheEntryOptions
        {
            Expiration = options.Value.Expiration,
            LocalCacheExpiration = options.Value.Expiration,
        };
        _staleEntryOptions = new HybridCacheEntryOptions
        {
            Expiration = options.Value.StaleExpiration,
            LocalCacheExpiration = options.Value.StaleExpiration,
        };
    }

    public string Name => _inner.Name;

    public async Task<ProviderResult> SearchAsync(string query, CancellationToken cancellationToken)
    {
        // The upstream searches ignore case, so "Redis" and "redis" share one entry.
        var normalizedQuery = query.ToLowerInvariant();
        var key = $"search:{Name}:{normalizedQuery}";
        var staleKey = $"search-stale:{Name}:{normalizedQuery}";

        // Runs only on a cache miss. HybridCache passes its own token, which is cancelled
        // only when every caller waiting for this key has cancelled.
        async ValueTask<IReadOnlyList<SearchItem>> FetchFromProvider(CancellationToken factoryCancellationToken)
        {
            var result = await _inner.SearchAsync(query, factoryCancellationToken);
            await _cache.SetAsync(staleKey, result.Items, _staleEntryOptions, cancellationToken: factoryCancellationToken);
            return result.Items;
        }

        try
        {
            var items = await _cache.GetOrCreateAsync(
                key,
                FetchFromProvider,
                _entryOptions,
                cancellationToken: cancellationToken);
            return new ProviderResult { Items = items };
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            var staleItems = await TryGetStaleAsync(staleKey, cancellationToken);
            if (staleItems is null)
            {
                throw;
            }

            // Logged here because the exception ends here; the aggregator only sees the stale flag.
            _logger.LogWarning(exception, "Source {Source} failed for query {Query}; returning stale results", Name, query);
            return new ProviderResult { Items = staleItems, IsStale = true };
        }
    }

    // HybridCache has no TryGet; these flags make GetOrCreateAsync only read:
    // no factory call, nothing written. Returns null when there is no copy.
    private async Task<IReadOnlyList<SearchItem>?> TryGetStaleAsync(string staleKey, CancellationToken cancellationToken)
    {
        return await _cache.GetOrCreateAsync<IReadOnlyList<SearchItem>?>(
            staleKey,
            factoryCancellationToken => ValueTask.FromResult<IReadOnlyList<SearchItem>?>(null),
            ReadOnlyEntryOptions,
            cancellationToken: cancellationToken);
    }
}
