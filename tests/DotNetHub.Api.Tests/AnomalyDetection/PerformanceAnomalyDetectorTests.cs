using DotNetHub.Api.AnomalyDetection;
using DotNetHub.Api.Statistics;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Tests.AnomalyDetection;

// Threshold 50%, at least 5 requests. Each reading holds the totals since startup,
// so "window" = latest reading minus the reading one window ago, "before" = that older reading.
public class PerformanceAnomalyDetectorTests
{
    // Before: 10 requests, 100 ms average. Window: 10 requests, 150 ms average = exactly the limit.
    [Fact]
    public void Check_WindowExactly50PercentSlower_LogsNothing()
    {
        // Arrange
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger);
        detector.Check(new[] { Totals("GitHub", 10, 1000) });

        // Act
        detector.Check(new[] { Totals("GitHub", 20, 2500) });

        // Assert
        Assert.Empty(logger.Entries);
    }

    // Before: 100 ms average. Window: 10 requests, 151 ms average.
    [Fact]
    public void Check_WindowMoreThan50PercentSlower_LogsWarning()
    {
        // Arrange
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger);
        detector.Check(new[] { Totals("GitHub", 10, 1000) });

        // Act
        detector.Check(new[] { Totals("GitHub", 20, 2510) });

        // Assert
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("GitHub", entry.Message);
        Assert.Contains("51% slower", entry.Message);
    }

    [Fact]
    public void Check_StillSlowOnNextCheck_DoesNotLogAgain()
    {
        // Arrange
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger);
        detector.Check(new[] { Totals("GitHub", 10, 1000) });
        detector.Check(new[] { Totals("GitHub", 20, 3000) });

        // Act: before 150 ms average, window 300 ms average.
        detector.Check(new[] { Totals("GitHub", 30, 6000) });

        // Assert
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
    }

    [Fact]
    public void Check_BackToNormal_LogsInformation()
    {
        // Arrange
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger);
        detector.Check(new[] { Totals("GitHub", 10, 1000) });
        detector.Check(new[] { Totals("GitHub", 20, 3000) });

        // Act: before 150 ms average, window 150 ms average.
        detector.Check(new[] { Totals("GitHub", 30, 4500) });

        // Assert
        Assert.Equal(2, logger.Entries.Count);
        Assert.Equal(LogLevel.Warning, logger.Entries[0].Level);
        Assert.Equal(LogLevel.Information, logger.Entries[1].Level);
        Assert.Contains("GitHub", logger.Entries[1].Message);
    }

    // Every window request takes 1000 ms against 100 ms before, but one side has only 4 requests.
    [Theory]
    [InlineData(4, 10)]
    [InlineData(10, 4)]
    public void Check_FewerThanMinimumRequests_LogsNothing(int requestsBefore, int requestsInWindow)
    {
        // Arrange
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger);
        var totalBefore = requestsBefore * 100;
        detector.Check(new[] { Totals("GitHub", requestsBefore, totalBefore) });

        // Act
        detector.Check(new[] { Totals("GitHub", requestsBefore + requestsInWindow, totalBefore + (requestsInWindow * 1000)) });

        // Assert
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void Check_BeforeAWholeWindowOfReadings_LogsNothing()
    {
        // Arrange: a window of two intervals needs three readings.
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger, windowIntervals: 2);
        detector.Check(new[] { Totals("GitHub", 10, 1000) });

        // Act: much slower, but only the second reading.
        detector.Check(new[] { Totals("GitHub", 20, 5000) });

        // Assert
        Assert.Empty(logger.Entries);
    }

    // Against the previous reading (200 ms average) the last interval looks normal;
    // against the reading one window ago (100 ms average) the window is 250 ms.
    [Fact]
    public void Check_ComparesWithTheReadingOneWindowAgo()
    {
        // Arrange
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger, windowIntervals: 2);
        detector.Check(new[] { Totals("GitHub", 10, 1000) });
        detector.Check(new[] { Totals("GitHub", 20, 4000) });

        // Act
        detector.Check(new[] { Totals("GitHub", 30, 6000) });

        // Assert
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("250 ms average", entry.Message);
    }

    [Fact]
    public void Check_ApiMissingFromTheOlderReading_IsSkipped()
    {
        // Arrange
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger);
        detector.Check(Array.Empty<ApiTotals>());

        // Act
        detector.Check(new[] { Totals("GitHub", 20, 5000) });

        // Assert
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void Check_TwoApis_AreJudgedSeparately()
    {
        // Arrange
        var logger = new FakeLogger<PerformanceAnomalyDetector>();
        var detector = CreateDetector(logger);
        detector.Check(new[] { Totals("GitHub", 10, 1000), Totals("NuGet", 10, 1000) });

        // Act: GitHub 200 ms in the window, NuGet still 100 ms.
        detector.Check(new[] { Totals("GitHub", 20, 3000), Totals("NuGet", 20, 2000) });

        // Assert
        var entry = Assert.Single(logger.Entries);
        Assert.Contains("GitHub", entry.Message);
        Assert.DoesNotContain("NuGet", entry.Message);
    }

    private static PerformanceAnomalyDetector CreateDetector(FakeLogger<PerformanceAnomalyDetector> logger, int windowIntervals = 1)
    {
        var options = new AnomalyDetectionOptions
        {
            Interval = TimeSpan.FromMinutes(1),
            Window = TimeSpan.FromMinutes(windowIntervals),
            ThresholdPercent = 50,
            MinimumRequests = 5,
        };
        return new PerformanceAnomalyDetector(Options.Create(options), logger);
    }

    private static ApiTotals Totals(string name, long requestCount, int totalMilliseconds)
    {
        return new ApiTotals
        {
            Name = name,
            RequestCount = requestCount,
            TotalDuration = TimeSpan.FromMilliseconds(totalMilliseconds),
        };
    }
}
