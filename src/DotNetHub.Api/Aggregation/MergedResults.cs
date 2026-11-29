using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Aggregation;

// TotalCount counts every item that passed the filter, not just this page.
public sealed record MergedResults(IReadOnlyList<SearchItem> Items, int TotalCount);
