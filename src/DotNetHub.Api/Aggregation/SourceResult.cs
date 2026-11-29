using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Aggregation;

public sealed record SourceResult
{
    public required string Source { get; init; }

    public required SourceStatus Status { get; init; }

    public required IReadOnlyList<SearchItem> Items { get; init; }
}
