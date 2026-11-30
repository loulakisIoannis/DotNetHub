namespace DotNetHub.Api.Statistics;

public sealed record StatisticsResponse
{
    public required IReadOnlyList<ApiStatistics> Apis { get; init; }
}
