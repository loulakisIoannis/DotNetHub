namespace DotNetHub.Api.Statistics;

public sealed record BucketStatistics
{
    public required PerformanceBucket Name { get; init; }

    public required long RequestCount { get; init; }

    public double? AverageResponseTimeMs { get; init; }
}
