using DotNetHub.Api.Aggregation;

namespace DotNetHub.Api.Search;

public sealed record SourceSummary
{
    public required string Name { get; init; }

    public required SourceStatus Status { get; init; }

    // What the source returned, before the since filter and paging.
    public required int ItemCount { get; init; }
}
