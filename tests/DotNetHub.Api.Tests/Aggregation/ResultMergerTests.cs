using DotNetHub.Api.Aggregation;
using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Tests.Aggregation;

public class ResultMergerTests
{
    [Fact]
    public void Merge_Relevance_InterleavesByRankInSourceOrder()
    {
        // Arrange
        var results = new[]
        {
            Success("NuGet", Item("NuGet", 1), Item("NuGet", 2)),
            Success("GitHub", Item("GitHub", 1), Item("GitHub", 2)),
            Success("StackOverflow", Item("StackOverflow", 1)),
        };

        // Act
        var merged = ResultMerger.Merge(results, since: null, SearchSort.Relevance, page: 1, pageSize: 20);

        // Assert
        Assert.Equal(new[] { "NuGet1", "GitHub1", "StackOverflow1", "NuGet2", "GitHub2" }, Keys(merged));
        Assert.Equal(5, merged.TotalCount);
    }

    [Fact]
    public void Merge_Popularity_SortsEachSourceByItsOwnMetricThenInterleaves()
    {
        // Arrange: NuGet values are far larger, yet GitHub still gets every second slot.
        var results = new[]
        {
            Success("NuGet", Item("NuGet", 1, popularity: 1_000), Item("NuGet", 2, popularity: 5_000_000)),
            Success("GitHub", Item("GitHub", 1, popularity: 5), Item("GitHub", 2, popularity: 7)),
        };

        // Act
        var merged = ResultMerger.Merge(results, since: null, SearchSort.Popularity, page: 1, pageSize: 20);

        // Assert
        Assert.Equal(new[] { "NuGet2", "GitHub2", "NuGet1", "GitHub1" }, Keys(merged));
    }

    [Fact]
    public void Merge_Newest_OrdersByDateAndPutsUndatedLastByRank()
    {
        // Arrange
        var results = new[]
        {
            Success("NuGet", Item("NuGet", 1), Item("NuGet", 2)),
            Success("GitHub", Item("GitHub", 1, lastActivity: Day(1)), Item("GitHub", 2, lastActivity: Day(3))),
            Success("StackOverflow", Item("StackOverflow", 1, lastActivity: Day(2))),
        };

        // Act
        var merged = ResultMerger.Merge(results, since: null, SearchSort.Newest, page: 1, pageSize: 20);

        // Assert
        Assert.Equal(new[] { "GitHub2", "StackOverflow1", "GitHub1", "NuGet1", "NuGet2" }, Keys(merged));
    }

    [Fact]
    public void Merge_Since_KeepsOnlyItemsOnOrAfterTheDateAndDropsUndated()
    {
        // Arrange
        var results = new[]
        {
            Success("NuGet", Item("NuGet", 1)),
            Success("GitHub",
                Item("GitHub", 1, lastActivity: Day(1)),
                Item("GitHub", 2, lastActivity: Day(3)),
                Item("GitHub", 3, lastActivity: Day(5))),
        };

        // Act
        var merged = ResultMerger.Merge(results, since: Day(3), SearchSort.Relevance, page: 1, pageSize: 20);

        // Assert: the boundary day is included.
        Assert.Equal(new[] { "GitHub2", "GitHub3" }, Keys(merged));
        Assert.Equal(2, merged.TotalCount);
    }

    [Fact]
    public void Merge_SecondPage_ReturnsThatSliceAndTotalOfAllItems()
    {
        // Arrange
        var results = new[] { Success("NuGet", Items("NuGet", 5)) };

        // Act
        var merged = ResultMerger.Merge(results, since: null, SearchSort.Relevance, page: 2, pageSize: 2);

        // Assert
        Assert.Equal(new[] { "NuGet3", "NuGet4" }, Keys(merged));
        Assert.Equal(5, merged.TotalCount);
    }

    [Fact]
    public void Merge_PageBeyondTheEnd_ReturnsEmptyPageWithTotal()
    {
        // Arrange
        var results = new[] { Success("NuGet", Items("NuGet", 5)) };

        // Act
        var merged = ResultMerger.Merge(results, since: null, SearchSort.Relevance, page: 4, pageSize: 2);

        // Assert
        Assert.Empty(merged.Items);
        Assert.Equal(5, merged.TotalCount);
    }

    [Fact]
    public void Merge_FailedSourceAndUnevenLengths_InterleaveTheRest()
    {
        // Arrange
        var results = new[]
        {
            Success("NuGet", Items("NuGet", 3)),
            Failed("GitHub"),
            Success("StackOverflow", Item("StackOverflow", 1)),
        };

        // Act
        var merged = ResultMerger.Merge(results, since: null, SearchSort.Relevance, page: 1, pageSize: 20);

        // Assert
        Assert.Equal(new[] { "NuGet1", "StackOverflow1", "NuGet2", "NuGet3" }, Keys(merged));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    public void Merge_PageOrPageSizeBelowOne_Throws(int page, int pageSize)
    {
        // Act + Assert
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ResultMerger.Merge(Array.Empty<SourceResult>(), since: null, SearchSort.Relevance, page, pageSize));
    }

    private static SourceResult Success(string source, params SearchItem[] items)
    {
        return new SourceResult { Source = source, Status = SourceStatus.Success, Items = items };
    }

    private static SourceResult Failed(string source)
    {
        return new SourceResult { Source = source, Status = SourceStatus.Failed, Items = Array.Empty<SearchItem>() };
    }

    private static SearchItem[] Items(string source, int count)
    {
        return Enumerable.Range(1, count).Select(rank => Item(source, rank)).ToArray();
    }

    private static SearchItem Item(string source, int rank, long popularity = 1, DateTimeOffset? lastActivity = null)
    {
        return new SearchItem
        {
            Source = source,
            Rank = rank,
            Title = $"{source} item {rank}",
            Url = $"https://example.test/{source}/{rank}",
            LastActivityAt = lastActivity,
            Popularity = new Popularity { Metric = "stars", Value = popularity },
        };
    }

    private static DateTimeOffset Day(int day)
    {
        return new DateTimeOffset(2025, 1, day, 0, 0, 0, TimeSpan.Zero);
    }

    private static IEnumerable<string> Keys(MergedResults merged)
    {
        return merged.Items.Select(item => $"{item.Source}{item.Rank}");
    }
}
