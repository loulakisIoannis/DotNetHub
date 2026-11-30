namespace DotNetHub.Api.Statistics;

public sealed record ApiTotals
{
    public required string Name { get; init; }

    public required long RequestCount { get; init; }

    public required TimeSpan TotalDuration { get; init; }
}
