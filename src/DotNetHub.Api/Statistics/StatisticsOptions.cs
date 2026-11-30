using System.ComponentModel.DataAnnotations;

namespace DotNetHub.Api.Statistics;

public sealed class StatisticsOptions
{
    public const string SectionName = "Statistics";

    [Range(typeof(TimeSpan), "00:00:00.001", "00:01:00")]
    public TimeSpan FastThreshold { get; init; }

    [Range(typeof(TimeSpan), "00:00:00.001", "00:01:00")]
    public TimeSpan SlowThreshold { get; init; }
}
