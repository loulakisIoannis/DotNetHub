using DotNetHub.Api.Providers;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Caching;

// Caches a provider's results per query. Only successful results are stored:
// when the provider throws, nothing is cached and the next request calls it again.
public sealed class CachingSearchProvider : ISearchProvider
{
    private readonly ISearchProvider _inner;
    private readonly HybridCache _cache;
    private readonly HybridCacheEntryOptions _entryOptions;

    public CachingSearchProvider(ISearchProvider inner, HybridCache cache, IOptions<SearchCacheOptions> options)
    {
        _inner = inner;
        _cache = cache;
        _entryOptions = new HybridCacheEntryOptions
        {
            Expiration = options.Value.Expiration,
            LocalCacheExpiration = options.Value.Expiration,
        };
    }

    public string Name => _inner.Name;

    public async Task<IReadOnlyList<SearchItem>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        // The upstream searches ignore case, so "Redis" and "redis" share one entry.
        var key = $"search:{Name}:{query.ToLowerInvariant()}";

        // Runs only on a cache miss. HybridCache passes its own token, which is cancelled
        // only when every caller waiting for this key has cancelled.
        async ValueTask<IReadOnlyList<SearchItem>> FetchFromProvider(CancellationToken factoryCancellationToken)
        {
            return await _inner.SearchAsync(query, factoryCancellationToken);
        }

        return await _cache.GetOrCreateAsync(
            key,
            FetchFromProvider,
            _entryOptions,
            cancellationToken: cancellationToken);
    }
}
