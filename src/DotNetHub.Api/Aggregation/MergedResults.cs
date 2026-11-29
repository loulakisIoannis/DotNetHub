using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Aggregation;

public sealed record MergedResults
{
    public required IReadOnlyList<SearchItem> Items { get; init; }

    public required int TotalCount { get; init; }
}
