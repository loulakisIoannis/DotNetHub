using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Search;

public sealed record SearchResponse
{
    public required int Page { get; init; }

    public required int PageSize { get; init; }

    public required int TotalCount { get; init; }

    public required IReadOnlyList<SourceSummary> Sources { get; init; }

    public required IReadOnlyList<SearchItem> Items { get; init; }
}
