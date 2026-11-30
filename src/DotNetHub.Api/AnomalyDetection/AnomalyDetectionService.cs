using DotNetHub.Api.Statistics;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.AnomalyDetection;

public sealed class AnomalyDetectionService : BackgroundService
{
    private readonly RequestStatisticsStore _store;
    private readonly PerformanceAnomalyDetector _detector;
    private readonly ILogger<AnomalyDetectionService> _logger;
    private readonly TimeSpan _interval;

    public AnomalyDetectionService(
        RequestStatisticsStore store,
        PerformanceAnomalyDetector detector,
        IOptions<AnomalyDetectionOptions> options,
        ILogger<AnomalyDetectionService> logger)
    {
        _store = store;
        _detector = detector;
        _logger = logger;
        _interval = options.Value.Interval;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using (var timer = new PeriodicTimer(_interval))
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                CheckOnce();
            }
        }
    }

    private void CheckOnce()
    {
        // An unhandled exception in a BackgroundService stops the whole app,
        // so a bug in the check must not take the search API down with it.
        try
        {
            _detector.Check(_store.GetTotals());
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Performance anomaly check failed.");
        }
    }
}
