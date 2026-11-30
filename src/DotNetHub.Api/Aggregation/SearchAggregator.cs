using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Aggregation;

public sealed class SearchAggregator
{
    private readonly IEnumerable<ISearchProvider> _providers;
    private readonly ILogger<SearchAggregator> _logger;

    public SearchAggregator(IEnumerable<ISearchProvider> providers, ILogger<SearchAggregator> logger)
    {
        _providers = providers;
        _logger = logger;
    }

    public IEnumerable<string> SourceNames => _providers.Select(provider => provider.Name);

    // Null or empty sources = all providers. Results keep the provider registration order.
    public async Task<IReadOnlyList<SourceResult>> SearchAsync(string query, IReadOnlyCollection<string>? sources, CancellationToken cancellationToken)
    {
        IEnumerable<ISearchProvider> selected = _providers;
        if (sources is not null && sources.Count > 0)
        {
            selected = _providers.Where(provider => sources.Contains(provider.Name, StringComparer.OrdinalIgnoreCase));
        }

        var tasks = selected.Select(provider => SearchSourceAsync(provider, query, cancellationToken));
        return await Task.WhenAll(tasks);
    }

    private async Task<SourceResult> SearchSourceAsync(ISearchProvider provider, string query, CancellationToken cancellationToken)
    {
        try
        {
            var result = await provider.SearchAsync(query, cancellationToken);
            var status = SourceStatus.Success;
            if (result.IsStale)
            {
                _logger.LogWarning("Source {Source} failed for query {Query}; returning stale results", provider.Name, query);
                status = SourceStatus.Stale;
            }

            return new SourceResult
            {
                Source = provider.Name,
                Status = status,
                Items = result.Items,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Source {Source} failed for query {Query}", provider.Name, query);
            return new SourceResult
            {
                Source = provider.Name,
                Status = SourceStatus.Failed,
                Items = Array.Empty<SearchItem>(),
            };
        }
    }
}
