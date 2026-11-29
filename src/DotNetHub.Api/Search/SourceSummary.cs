using DotNetHub.Api.Aggregation;

namespace DotNetHub.Api.Search;

// ItemCount is what the source returned, before the since filter and paging.
public sealed record SourceSummary(string Name, SourceStatus Status, int ItemCount);
