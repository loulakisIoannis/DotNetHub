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
            .Select(result => result.Items.Where(item => IsOnOrAfter(item, since)))
            .ToList();

        IEnumerable<SearchItem> sorted;
        switch (sort)
        {
            case SearchSort.Relevance:
                sorted = SortByRelevance(perSource);
                break;
            case SearchSort.Popularity:
                sorted = SortByPopularity(perSource);
                break;
            case SearchSort.Newest:
                sorted = SortByNewest(perSource);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(sort), sort, null);
        }

        var all = sorted.ToList();
        var itemsToSkip = (page - 1) * pageSize;
        var pageItems = all.Skip(itemsToSkip).Take(pageSize).ToList();

        return new MergedResults
        {
            Items = pageItems,
            TotalCount = all.Count,
        };
    }

    // No since = keep everything; with since, undated items are dropped.
    private static bool IsOnOrAfter(SearchItem item, DateTimeOffset? since)
    {
        if (since is null)
        {
            return true;
        }

        if (item.LastActivityAt is null)
        {
            return false;
        }

        return item.LastActivityAt.Value >= since.Value;
    }

    private static IEnumerable<SearchItem> SortByRelevance(IEnumerable<IEnumerable<SearchItem>> perSource)
    {
        var sortedPerSource = perSource.Select(items => items.OrderBy(item => item.Rank));
        return Interleave(sortedPerSource);
    }

    // Raw metrics are not comparable across sources (downloads vs stars vs votes),
    // so each source is sorted by its own metric before interleaving.
    private static IEnumerable<SearchItem> SortByPopularity(IEnumerable<IEnumerable<SearchItem>> perSource)
    {
        var sortedPerSource = perSource.Select(items => items
            .OrderByDescending(item => item.Popularity.Value)
            .ThenBy(item => item.Rank));
        return Interleave(sortedPerSource);
    }

    private static IEnumerable<SearchItem> SortByNewest(IEnumerable<IEnumerable<SearchItem>> perSource)
    {
        return perSource
            .SelectMany(items => items)
            .OrderByDescending(item => item.LastActivityAt.HasValue)
            .ThenByDescending(item => item.LastActivityAt)
            .ThenBy(item => item.Rank);
    }

    // Round-robin across sources: [N1, N2] + [G1] + [S1, S2] -> N1, G1, S1, N2, S2.
    // OrderBy keeps equal items in their original order, so each round follows the source order.
    private static IEnumerable<SearchItem> Interleave(IEnumerable<IEnumerable<SearchItem>> perSource)
    {
        return perSource
            .SelectMany(items => items.Select((item, position) => (item, position)))
            .OrderBy(entry => entry.position)
            .Select(entry => entry.item);
    }
}
