using Microsoft.Extensions.Options;
using System.Collections.Concurrent;

namespace DotNetHub.Api.Statistics;

// In-memory request statistics per external API.
public sealed class RequestStatisticsStore
{
    private readonly ConcurrentDictionary<string, ApiCounters> _apis = new ConcurrentDictionary<string, ApiCounters>();
    private readonly TimeSpan _fastThreshold;
    private readonly TimeSpan _slowThreshold;

    public RequestStatisticsStore(IOptions<StatisticsOptions> options)
    {
        _fastThreshold = options.Value.FastThreshold;
        _slowThreshold = options.Value.SlowThreshold;
    }

    public void Record(string apiName, TimeSpan duration)
    {
        var counters = _apis.GetOrAdd(apiName, name => new ApiCounters());
        counters.Add(Classify(duration), duration);
    }

    public IReadOnlyList<ApiStatistics> GetSnapshot()
    {
        return _apis
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => entry.Value.ToStatistics(entry.Key))
            .ToList();
    }

    // Exact sums for comparing readings over time. Rebuilding them from the snapshot's
    // rounded averages would multiply the rounding error by the request count.
    public IReadOnlyList<ApiTotals> GetTotals()
    {
        return _apis
            .Select(entry => entry.Value.ToTotals(entry.Key))
            .ToList();
    }

    private PerformanceBucket Classify(TimeSpan duration)
    {
        if (duration < _fastThreshold)
        {
            return PerformanceBucket.Fast;
        }

        if (duration > _slowThreshold)
        {
            return PerformanceBucket.Slow;
        }

        return PerformanceBucket.Average;
    }

    private static double? AverageMilliseconds(TimeSpan totalDuration, long requestCount)
    {
        if (requestCount == 0)
        {
            return null;
        }

        return Math.Round(totalDuration.TotalMilliseconds / requestCount, 1);
    }

    private sealed class ApiCounters
    {
        private readonly Lock _sync = new Lock();
        private readonly Dictionary<PerformanceBucket, BucketTotals> _buckets = new Dictionary<PerformanceBucket, BucketTotals>();

        public ApiCounters()
        {
            foreach (var bucket in Enum.GetValues<PerformanceBucket>())
            {
                _buckets[bucket] = new BucketTotals();
            }
        }

        public void Add(PerformanceBucket bucket, TimeSpan duration)
        {
            lock (_sync)
            {
                var totals = _buckets[bucket];
                totals.RequestCount++;
                totals.TotalDuration += duration;
            }
        }

        public ApiStatistics ToStatistics(string apiName)
        {
            var buckets = new List<BucketStatistics>();
            long totalRequests = 0;
            var totalDuration = TimeSpan.Zero;

            lock (_sync)
            {
                foreach (var bucket in Enum.GetValues<PerformanceBucket>())
                {
                    var totals = _buckets[bucket];
                    buckets.Add(new BucketStatistics
                    {
                        Name = bucket,
                        RequestCount = totals.RequestCount,
                        AverageResponseTimeMs = AverageMilliseconds(totals.TotalDuration, totals.RequestCount),
                    });
                    totalRequests += totals.RequestCount;
                    totalDuration += totals.TotalDuration;
                }
            }

            return new ApiStatistics
            {
                Name = apiName,
                TotalRequests = totalRequests,
                AverageResponseTimeMs = AverageMilliseconds(totalDuration, totalRequests),
                Buckets = buckets,
            };
        }

        public ApiTotals ToTotals(string apiName)
        {
            long requestCount = 0;
            var totalDuration = TimeSpan.Zero;

            lock (_sync)
            {
                foreach (var totals in _buckets.Values)
                {
                    requestCount += totals.RequestCount;
                    totalDuration += totals.TotalDuration;
                }
            }

            return new ApiTotals
            {
                Name = apiName,
                RequestCount = requestCount,
                TotalDuration = totalDuration,
            };
        }
    }

    private sealed class BucketTotals
    {
        public long RequestCount { get; set; }

        public TimeSpan TotalDuration { get; set; }
    }
}
