using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Aggregation;

public sealed class SearchAggregator(IEnumerable<ISearchProvider> providers, ILogger<SearchAggregator> logger)
{
    // Null or empty sources = all providers. Results keep the provider registration order.
    public async Task<IReadOnlyList<SourceResult>> SearchAsync(string query, IReadOnlyCollection<string>? sources, CancellationToken cancellationToken)
    {
        var selected = sources is { Count: > 0 }
            ? providers.Where(p => sources.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
            : providers;

        return await Task.WhenAll(selected.Select(p => SearchSourceAsync(p, query, cancellationToken)));
    }

    private async Task<SourceResult> SearchSourceAsync(ISearchProvider provider, string query, CancellationToken cancellationToken)
    {
        try
        {
            var items = await provider.SearchAsync(query, cancellationToken);
            return new SourceResult(provider.Name, SourceStatus.Success, items);
        }
        // Only the caller's own cancellation propagates; a cancellation from elsewhere
        // (e.g. an HttpClient timeout) is a failure of this source.
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Source {Source} failed for query {Query}", provider.Name, query);
            return new SourceResult(provider.Name, SourceStatus.Failed, []);
        }
    }
}
