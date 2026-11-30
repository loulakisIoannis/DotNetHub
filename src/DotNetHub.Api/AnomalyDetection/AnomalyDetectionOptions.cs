using System.ComponentModel.DataAnnotations;

namespace DotNetHub.Api.AnomalyDetection;

public sealed class AnomalyDetectionOptions
{
    public const string SectionName = "AnomalyDetection";

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Interval { get; init; }

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Window { get; init; }

    [Range(1, 1000)]
    public int ThresholdPercent { get; init; }

    [Range(1, 1000)]
    public int MinimumRequests { get; init; }

    // The window must cover a whole number of intervals, so one reading falls exactly one window back.
    public bool IsWindowWholeMultipleOfInterval()
    {
        // A zero interval is reported by [Range]; skipping it here only avoids dividing by zero.
        if (Interval <= TimeSpan.Zero)
        {
            return true;
        }

        return Window.Ticks % Interval.Ticks == 0;
    }
}
