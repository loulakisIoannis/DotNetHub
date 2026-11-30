using DotNetHub.Api.Statistics;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.AnomalyDetection;

// Compares each API's average response time over the last window with its average before
// the window, and logs only when an API enters or leaves the anomaly state.
// Only the background service calls Check, one call at a time, so the fields need no lock.
public sealed class PerformanceAnomalyDetector
{
    private readonly ILogger<PerformanceAnomalyDetector> _logger;
    private readonly TimeSpan _window;
    private readonly double _thresholdRatio;
    private readonly int _minimumRequests;
    private readonly int _readingsToKeep;
    private readonly Queue<Dictionary<string, ApiTotals>> _readings = new Queue<Dictionary<string, ApiTotals>>();
    private readonly HashSet<string> _anomalousApis = new HashSet<string>();

    public PerformanceAnomalyDetector(IOptions<AnomalyDetectionOptions> options, ILogger<PerformanceAnomalyDetector> logger)
    {
        _logger = logger;
        _window = options.Value.Window;
        _thresholdRatio = 1 + (options.Value.ThresholdPercent / 100.0);
        _minimumRequests = options.Value.MinimumRequests;

        // The current reading plus one per interval back, so the oldest is exactly one window ago.
        _readingsToKeep = (int)(options.Value.Window.Ticks / options.Value.Interval.Ticks) + 1;
    }

    public void Check(IReadOnlyList<ApiTotals> currentTotals)
    {
        var current = currentTotals.ToDictionary(totals => totals.Name);
        _readings.Enqueue(current);

        if (_readings.Count > _readingsToKeep)
        {
            _readings.Dequeue();
        }

        if (_readings.Count < _readingsToKeep)
        {
            return;
        }

        var windowStart = _readings.Peek();

        foreach (var now in current.Values)
        {
            if (windowStart.TryGetValue(now.Name, out var before))
            {
                CheckApi(now, before);
            }
        }
    }

    private void CheckApi(ApiTotals now, ApiTotals before)
    {
        var windowRequests = now.RequestCount - before.RequestCount;

        if (windowRequests < _minimumRequests || before.RequestCount < _minimumRequests)
        {
            return;
        }

        var windowAverageMs = (now.TotalDuration - before.TotalDuration).TotalMilliseconds / windowRequests;
        var baselineAverageMs = before.TotalDuration.TotalMilliseconds / before.RequestCount;
        var isAnomalous = windowAverageMs > baselineAverageMs * _thresholdRatio;

        if (isAnomalous)
        {
            if (!_anomalousApis.Contains(now.Name))
            {
                _anomalousApis.Add(now.Name);
                var percentSlower = Math.Round(((windowAverageMs / baselineAverageMs) - 1) * 100);
                _logger.LogWarning(
                    "Performance anomaly for {Api}: {WindowAverageMs} ms average over the last {Window} vs {BaselineAverageMs} ms before ({PercentSlower}% slower, {WindowRequests} requests).",
                    now.Name,
                    Math.Round(windowAverageMs, 1),
                    _window,
                    Math.Round(baselineAverageMs, 1),
                    percentSlower,
                    windowRequests);
            }
        }
        else
        {
            if (_anomalousApis.Contains(now.Name))
            {
                _anomalousApis.Remove(now.Name);
                _logger.LogInformation(
                    "{Api} response times back to normal: {WindowAverageMs} ms average over the last {Window} vs {BaselineAverageMs} ms before.",
                    now.Name,
                    Math.Round(windowAverageMs, 1),
                    _window,
                    Math.Round(baselineAverageMs, 1));
            }
        }
    }
}
