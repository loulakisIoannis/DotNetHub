using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Search;

public sealed record SearchResponse(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<SourceSummary> Sources,
    IReadOnlyList<SearchItem> Items);
