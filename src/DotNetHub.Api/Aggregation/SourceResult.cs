using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Aggregation;

public sealed record SourceResult(string Source, SourceStatus Status, IReadOnlyList<SearchItem> Items);
