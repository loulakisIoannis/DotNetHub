namespace DotNetHub.Api.Statistics;

public sealed record ApiStatistics
{
    public required string Name { get; init; }

    public required long TotalRequests { get; init; }

    public double? AverageResponseTimeMs { get; init; }

    public required IReadOnlyList<BucketStatistics> Buckets { get; init; }
}
