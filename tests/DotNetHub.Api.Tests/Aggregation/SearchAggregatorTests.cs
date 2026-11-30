using DotNetHub.Api.Aggregation;
using DotNetHub.Api.Providers;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace DotNetHub.Api.Tests.Aggregation;

public class SearchAggregatorTests
{
    [Fact]
    public async Task SearchAsync_AllSucceed_ReturnsSuccessPerSourceInRegistrationOrder()
    {
        // Arrange
        var aggregator = CreateAggregator(
            FakeSearchProvider.Returning("NuGet", Item("NuGet", 1), Item("NuGet", 2)),
            FakeSearchProvider.Returning("GitHub", Item("GitHub", 1)));

        // Act
        var results = await aggregator.SearchAsync("redis", sources: null, CancellationToken.None);

        // Assert
        Assert.Collection(
            results,
            nuget =>
            {
                Assert.Equal("NuGet", nuget.Source);
                Assert.Equal(SourceStatus.Success, nuget.Status);
                Assert.Equal(2, nuget.Items.Count);
            },
            github =>
            {
                Assert.Equal("GitHub", github.Source);
                Assert.Equal(SourceStatus.Success, github.Status);
                Assert.Single(github.Items);
            });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SearchAsync_ProviderThrows_MarksItFailedAndKeepsOthers(bool throwsSynchronously)
    {
        // Arrange
        var exception = new HttpRequestException("boom");
        FakeSearchProvider failing;
        if (throwsSynchronously)
        {
            failing = FakeSearchProvider.Throwing("GitHub", exception);
        }
        else
        {
            failing = FakeSearchProvider.Failing("GitHub", exception);
        }

        var aggregator = CreateAggregator(
            FakeSearchProvider.Returning("NuGet", Item("NuGet", 1)),
            failing,
            FakeSearchProvider.Returning("StackOverflow", Item("StackOverflow", 1)));

        // Act
        var results = await aggregator.SearchAsync("redis", sources: null, CancellationToken.None);

        // Assert
        Assert.Equal(
            new[] { SourceStatus.Success, SourceStatus.Failed, SourceStatus.Success },
            results.Select(result => result.Status));
        Assert.Empty(results[1].Items);
    }

    [Fact]
    public async Task SearchAsync_EmptyResult_IsSuccessNotFailure()
    {
        // Arrange
        var aggregator = CreateAggregator(FakeSearchProvider.Returning("NuGet"));

        // Act
        var results = await aggregator.SearchAsync("nothing-matches", sources: null, CancellationToken.None);

        // Assert
        var result = Assert.Single(results);
        Assert.Equal(SourceStatus.Success, result.Status);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task SearchAsync_ProviderTimesOut_MarksItFailed()
    {
        // Arrange: an HttpClient timeout surfaces as TaskCanceledException while the caller's token is not cancelled.
        var aggregator = CreateAggregator(FakeSearchProvider.Failing("GitHub", new TaskCanceledException("timeout")));

        // Act
        var results = await aggregator.SearchAsync("redis", sources: null, CancellationToken.None);

        // Assert
        Assert.Equal(SourceStatus.Failed, Assert.Single(results).Status);
    }

    [Fact]
    public async Task SearchAsync_CallerCancels_Throws()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var aggregator = CreateAggregator(
            FakeSearchProvider.WaitingForCancellation("NuGet"),
            FakeSearchProvider.Returning("GitHub", Item("GitHub", 1)));

        // Act + Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => aggregator.SearchAsync("redis", sources: null, cts.Token));
    }

    [Fact]
    public async Task SearchAsync_SourcesFilter_CallsOnlySelectedProvidersIgnoringCase()
    {
        // Arrange
        var nuget = FakeSearchProvider.Returning("NuGet", Item("NuGet", 1));
        var github = FakeSearchProvider.Returning("GitHub", Item("GitHub", 1));
        var stackOverflow = FakeSearchProvider.Returning("StackOverflow", Item("StackOverflow", 1));
        var aggregator = CreateAggregator(nuget, github, stackOverflow);

        // Act
        var results = await aggregator.SearchAsync("redis", new[] { "github" }, CancellationToken.None);

        // Assert
        Assert.Equal("GitHub", Assert.Single(results).Source);
        Assert.Equal(0, nuget.CallCount);
        Assert.Equal(1, github.CallCount);
        Assert.Equal(0, stackOverflow.CallCount);
    }

    [Fact]
    public async Task SearchAsync_RunsProvidersConcurrently()
    {
        // Arrange: A can only finish after B has started. If the calls ran one after
        // another, A would wait for B forever; the time limit turns that into a failure.
        // Custom behaviour: the two providers must coordinate, which no factory method covers.
        var bStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var a = new FakeSearchProvider("A", async cancellationToken =>
        {
            await bStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            return new[] { Item("A", 1) };
        });
        var b = new FakeSearchProvider("B", cancellationToken =>
        {
            bStarted.SetResult();
            IReadOnlyList<SearchItem> result = new[] { Item("B", 1) };
            return Task.FromResult(result);
        });
        var aggregator = CreateAggregator(a, b);

        // Act
        var results = await aggregator.SearchAsync("redis", sources: null, CancellationToken.None);

        // Assert: both succeeded, and order follows registration even though B finished first.
        Assert.Equal(new[] { "A", "B" }, results.Select(result => result.Source));
        Assert.All(results, result => Assert.Equal(SourceStatus.Success, result.Status));
    }

    [Fact]
    public async Task SearchAsync_ProviderReturnsStaleResults_MarksItStaleWithItems()
    {
        // Arrange
        var aggregator = CreateAggregator(
            FakeSearchProvider.Returning("NuGet", Item("NuGet", 1)),
            FakeSearchProvider.ReturningStale("GitHub", Item("GitHub", 1)));

        // Act
        var results = await aggregator.SearchAsync("redis", sources: null, CancellationToken.None);

        // Assert
        var github = results[1];
        Assert.Equal(SourceStatus.Stale, github.Status);
        Assert.Equal("GitHub item 1", Assert.Single(github.Items).Title);
        Assert.Equal(SourceStatus.Success, results[0].Status);
    }

    private static SearchAggregator CreateAggregator(params ISearchProvider[] providers)
    {
        return new SearchAggregator(providers, NullLogger<SearchAggregator>.Instance);
    }

    private static SearchItem Item(string source, int rank)
    {
        return new SearchItem
        {
            Source = source,
            Rank = rank,
            Title = $"{source} item {rank}",
            Url = $"https://example.test/{source}/{rank}",
            Popularity = new Popularity { Metric = "stars", Value = 1 },
        };
    }
}
