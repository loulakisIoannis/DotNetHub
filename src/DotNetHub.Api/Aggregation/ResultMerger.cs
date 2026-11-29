using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Aggregation;

public static class ResultMerger
{
    // Order: filter, then sort, then page, so TotalCount and page boundaries reflect the filter.
    public static MergedResults Merge(IReadOnlyList<SourceResult> results, DateTimeOffset? since, SearchSort sort, int page, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        var perSource = results
            .Select(r => r.Items.Where(item => IsOnOrAfter(item, since)))
            .ToList();

        var sorted = sort switch
        {
            SearchSort.Relevance => SortByRelevance(perSource),
            SearchSort.Popularity => SortByPopularity(perSource),
            SearchSort.Newest => SortByNewest(perSource),
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
        };

        var all = sorted.ToList();
        var pageItems = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new MergedResults(pageItems, all.Count);
    }

    // No since = keep everything; with since, undated items are dropped.
    private static bool IsOnOrAfter(SearchItem item, DateTimeOffset? since) =>
        since is null || (item.LastActivityAt is { } date && date >= since);

    private static IEnumerable<SearchItem> SortByRelevance(IEnumerable<IEnumerable<SearchItem>> perSource) =>
        Interleave(perSource.Select(items => items.OrderBy(i => i.Rank)));

    // Raw metrics are not comparable across sources (downloads vs stars vs votes),
    // so each source is sorted by its own metric before interleaving.
    private static IEnumerable<SearchItem> SortByPopularity(IEnumerable<IEnumerable<SearchItem>> perSource) =>
        Interleave(perSource.Select(items => items
            .OrderByDescending(i => i.Popularity.Value)
            .ThenBy(i => i.Rank)));

    private static IEnumerable<SearchItem> SortByNewest(IEnumerable<IEnumerable<SearchItem>> perSource) =>
        perSource
            .SelectMany(items => items)
            .OrderByDescending(i => i.LastActivityAt.HasValue)
            .ThenByDescending(i => i.LastActivityAt)
            .ThenBy(i => i.Rank);

    // Round-robin across sources: [N1, N2] + [G1] + [S1, S2] -> N1, G1, S1, N2, S2.
    // OrderBy keeps equal items in their original order, so each round follows the source order.
    private static IEnumerable<SearchItem> Interleave(IEnumerable<IEnumerable<SearchItem>> perSource) =>
        perSource
            .SelectMany(items => items.Select((item, position) => (item, position)))
            .OrderBy(x => x.position)
            .Select(x => x.item);
}
