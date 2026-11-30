using DotNetHub.Api.Statistics;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Tests.Statistics;

public class RequestStatisticsStoreTests
{
    // Fast is below 300 ms, Slow is above 1000 ms; both boundaries belong to Average.
    [Theory]
    [InlineData(299, PerformanceBucket.Fast)]
    [InlineData(300, PerformanceBucket.Average)]
    [InlineData(1000, PerformanceBucket.Average)]
    [InlineData(1001, PerformanceBucket.Slow)]
    public void Record_Duration_LandsInExpectedBucket(int milliseconds, PerformanceBucket expected)
    {
        // Arrange
        var store = CreateStore();

        // Act
        store.Record("GitHub", TimeSpan.FromMilliseconds(milliseconds));

        // Assert
        var statistics = Assert.Single(store.GetSnapshot());
        Assert.Equal(1, Bucket(statistics, expected).RequestCount);
    }

    [Fact]
    public void GetSnapshot_ComputesTotalsAndAveragesPerApiAndBucket()
    {
        // Arrange
        var store = CreateStore();
        store.Record("GitHub", TimeSpan.FromMilliseconds(250));
        store.Record("GitHub", TimeSpan.FromMilliseconds(450));
        store.Record("GitHub", TimeSpan.FromMilliseconds(1200));

        // Act
        var statistics = Assert.Single(store.GetSnapshot());

        // Assert
        Assert.Equal("GitHub", statistics.Name);
        Assert.Equal(3, statistics.TotalRequests);
        Assert.Equal(633.3, statistics.AverageResponseTimeMs);
        Assert.Equal(
            new[] { PerformanceBucket.Fast, PerformanceBucket.Average, PerformanceBucket.Slow },
            statistics.Buckets.Select(bucket => bucket.Name));
        Assert.Equal(250.0, Bucket(statistics, PerformanceBucket.Fast).AverageResponseTimeMs);
        Assert.Equal(450.0, Bucket(statistics, PerformanceBucket.Average).AverageResponseTimeMs);
        Assert.Equal(1200.0, Bucket(statistics, PerformanceBucket.Slow).AverageResponseTimeMs);
    }

    [Fact]
    public void GetSnapshot_EmptyBucket_HasZeroCountAndNullAverage()
    {
        // Arrange
        var store = CreateStore();
        store.Record("GitHub", TimeSpan.FromMilliseconds(100));

        // Act
        var statistics = Assert.Single(store.GetSnapshot());

        // Assert
        var slow = Bucket(statistics, PerformanceBucket.Slow);
        Assert.Equal(0, slow.RequestCount);
        Assert.Null(slow.AverageResponseTimeMs);
    }

    [Fact]
    public void GetSnapshot_NoRequests_IsEmpty()
    {
        // Arrange
        var store = CreateStore();

        // Act
        var snapshot = store.GetSnapshot();

        // Assert
        Assert.Empty(snapshot);
    }

    [Fact]
    public void GetSnapshot_ListsApisInNameOrder()
    {
        // Arrange
        var store = CreateStore();
        store.Record("StackOverflow", TimeSpan.FromMilliseconds(100));
        store.Record("NuGet", TimeSpan.FromMilliseconds(100));
        store.Record("GitHub", TimeSpan.FromMilliseconds(100));

        // Act
        var snapshot = store.GetSnapshot();

        // Assert
        Assert.Equal(
            new[] { "GitHub", "NuGet", "StackOverflow" },
            snapshot.Select(statistics => statistics.Name));
    }

    [Fact]
    public void GetTotals_ReturnsExactCountAndDurationPerApi()
    {
        // Arrange
        var store = CreateStore();
        store.Record("GitHub", TimeSpan.FromMilliseconds(250));
        store.Record("GitHub", TimeSpan.FromMilliseconds(450));
        store.Record("GitHub", TimeSpan.FromMilliseconds(1200));
        store.Record("NuGet", TimeSpan.FromMilliseconds(100));

        // Act
        var totals = store.GetTotals();

        // Assert
        Assert.Equal(2, totals.Count);
        var gitHub = totals.Single(api => api.Name == "GitHub");
        Assert.Equal(3, gitHub.RequestCount);
        Assert.Equal(TimeSpan.FromMilliseconds(1900), gitHub.TotalDuration);
        var nuGet = totals.Single(api => api.Name == "NuGet");
        Assert.Equal(1, nuGet.RequestCount);
        Assert.Equal(TimeSpan.FromMilliseconds(100), nuGet.TotalDuration);
    }

    // Many threads write to the same API, and so through the same lock, at the same time.
    // Without the lock, parallel count++ loses updates and this test fails.
    [Fact]
    public void Record_FromManyThreadsAtOnce_LosesNoRequests()
    {
        // Arrange
        var store = CreateStore();
        const int RequestCount = 100_000;

        // Act
        Parallel.For(0, RequestCount, index =>
        {
            store.Record("GitHub", TimeSpan.FromMilliseconds(1));
        });

        // Assert
        var statistics = Assert.Single(store.GetSnapshot());
        Assert.Equal(RequestCount, statistics.TotalRequests);
        Assert.Equal(RequestCount, Bucket(statistics, PerformanceBucket.Fast).RequestCount);
        Assert.Equal(1.0, statistics.AverageResponseTimeMs);
    }

    private static RequestStatisticsStore CreateStore()
    {
        var options = new StatisticsOptions
        {
            FastThreshold = TimeSpan.FromMilliseconds(300),
            SlowThreshold = TimeSpan.FromMilliseconds(1000),
        };
        return new RequestStatisticsStore(Options.Create(options));
    }

    private static BucketStatistics Bucket(ApiStatistics statistics, PerformanceBucket name)
    {
        return statistics.Buckets.Single(bucket => bucket.Name == name);
    }
}
