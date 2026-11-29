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
            Returns("NuGet", Item("NuGet", 1), Item("NuGet", 2)),
            Returns("GitHub", Item("GitHub", 1)));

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
        var failing = new FakeSearchProvider("GitHub", _ => throwsSynchronously
            ? throw new HttpRequestException("boom")
            : Task.FromException<IReadOnlyList<SearchItem>>(new HttpRequestException("boom")));
        var aggregator = CreateAggregator(
            Returns("NuGet", Item("NuGet", 1)),
            failing,
            Returns("StackOverflow", Item("StackOverflow", 1)));

        // Act
        var results = await aggregator.SearchAsync("redis", sources: null, CancellationToken.None);

        // Assert
        Assert.Equal(
            [SourceStatus.Success, SourceStatus.Failed, SourceStatus.Success],
            results.Select(r => r.Status));
        Assert.Empty(results[1].Items);
    }

    [Fact]
    public async Task SearchAsync_EmptyResult_IsSuccessNotFailure()
    {
        // Arrange
        var aggregator = CreateAggregator(Returns("NuGet"));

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
        var timingOut = new FakeSearchProvider("GitHub", _ =>
            Task.FromException<IReadOnlyList<SearchItem>>(new TaskCanceledException("timeout")));
        var aggregator = CreateAggregator(timingOut);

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
        var waiting = new FakeSearchProvider("NuGet", async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return [];
        });
        var aggregator = CreateAggregator(waiting, Returns("GitHub", Item("GitHub", 1)));

        // Act + Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => aggregator.SearchAsync("redis", sources: null, cts.Token));
    }

    [Fact]
    public async Task SearchAsync_SourcesFilter_CallsOnlySelectedProvidersIgnoringCase()
    {
        // Arrange
        var nuget = Returns("NuGet", Item("NuGet", 1));
        var github = Returns("GitHub", Item("GitHub", 1));
        var stackOverflow = Returns("StackOverflow", Item("StackOverflow", 1));
        var aggregator = CreateAggregator(nuget, github, stackOverflow);

        // Act
        var results = await aggregator.SearchAsync("redis", ["github"], CancellationToken.None);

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
        var bStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var a = new FakeSearchProvider("A", async _ =>
        {
            await bStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            return [Item("A", 1)];
        });
        var b = new FakeSearchProvider("B", _ =>
        {
            bStarted.SetResult();
            return Task.FromResult<IReadOnlyList<SearchItem>>([Item("B", 1)]);
        });
        var aggregator = CreateAggregator(a, b);

        // Act
        var results = await aggregator.SearchAsync("redis", sources: null, CancellationToken.None);

        // Assert: both succeeded, and order follows registration even though B finished first.
        Assert.Equal(["A", "B"], results.Select(r => r.Source));
        Assert.All(results, r => Assert.Equal(SourceStatus.Success, r.Status));
    }

    private static SearchAggregator CreateAggregator(params ISearchProvider[] providers) =>
        new(providers, NullLogger<SearchAggregator>.Instance);

    private static FakeSearchProvider Returns(string name, params SearchItem[] items) =>
        new(name, _ => Task.FromResult<IReadOnlyList<SearchItem>>(items));

    private static SearchItem Item(string source, int rank) =>
        new()
        {
            Source = source,
            Rank = rank,
            Title = $"{source} item {rank}",
            Url = $"https://example.test/{source}/{rank}",
            Popularity = new Popularity { Metric = "stars", Value = 1 },
        };
}
