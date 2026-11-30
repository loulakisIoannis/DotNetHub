using DotNetHub.Api.Caching;
using DotNetHub.Api.Providers;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Tests.Caching;

public class CachingSearchProviderTests
{
    [Fact]
    public async Task SearchAsync_SameQueryTwice_CallsProviderOnce()
    {
        // Arrange
        var inner = FakeSearchProvider.Returning("GitHub", Item("GitHub", 1));
        var provider = CreateCachingProvider(inner, CreateCache());

        // Act
        await provider.SearchAsync("redis", CancellationToken.None);
        var second = await provider.SearchAsync("redis", CancellationToken.None);

        // Assert
        Assert.Equal(1, inner.CallCount);
        Assert.Equal("GitHub item 1", Assert.Single(second.Items).Title);
    }

    [Fact]
    public async Task SearchAsync_QueryDiffersOnlyInCase_SharesOneEntry()
    {
        // Arrange
        var inner = FakeSearchProvider.Returning("GitHub", Item("GitHub", 1));
        var provider = CreateCachingProvider(inner, CreateCache());

        // Act
        await provider.SearchAsync("Redis", CancellationToken.None);
        await provider.SearchAsync("redis", CancellationToken.None);

        // Assert
        Assert.Equal(1, inner.CallCount);
    }

    [Fact]
    public async Task SearchAsync_TwoProvidersSameQuery_KeepSeparateEntries()
    {
        // Arrange
        var cache = CreateCache();
        var nugetInner = FakeSearchProvider.Returning("NuGet", Item("NuGet", 1));
        var githubInner = FakeSearchProvider.Returning("GitHub", Item("GitHub", 1));
        var nuget = CreateCachingProvider(nugetInner, cache);
        var github = CreateCachingProvider(githubInner, cache);

        // Act
        var nugetResult = await nuget.SearchAsync("redis", CancellationToken.None);
        var githubResult = await github.SearchAsync("redis", CancellationToken.None);

        // Assert
        Assert.Equal(1, nugetInner.CallCount);
        Assert.Equal(1, githubInner.CallCount);
        Assert.Equal("NuGet", Assert.Single(nugetResult.Items).Source);
        Assert.Equal("GitHub", Assert.Single(githubResult.Items).Source);
    }

    [Fact]
    public async Task SearchAsync_ProviderFails_IsNotCached()
    {
        // Arrange
        var inner = FakeSearchProvider.Failing("GitHub", new HttpRequestException("boom"));
        var provider = CreateCachingProvider(inner, CreateCache());

        // Act + Assert
        await Assert.ThrowsAsync<HttpRequestException>(() => provider.SearchAsync("redis", CancellationToken.None));
        await Assert.ThrowsAsync<HttpRequestException>(() => provider.SearchAsync("redis", CancellationToken.None));
        Assert.Equal(2, inner.CallCount);
    }

    [Fact]
    public async Task SearchAsync_EmptyResult_IsCached()
    {
        // Arrange
        var inner = FakeSearchProvider.Returning("GitHub");
        var provider = CreateCachingProvider(inner, CreateCache());

        // Act
        await provider.SearchAsync("nothing-matches", CancellationToken.None);
        var second = await provider.SearchAsync("nothing-matches", CancellationToken.None);

        // Assert
        Assert.Equal(1, inner.CallCount);
        Assert.Empty(second.Items);
    }

    [Fact]
    public async Task SearchAsync_ConcurrentRequestsOnEmptyCache_CallProviderOnce()
    {
        // Arrange: the provider waits until the test releases it, so the second request
        // arrives while the first one is still running.
        // Custom behaviour: the test must decide when the provider finishes, which no factory method covers.
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inner = new FakeSearchProvider("GitHub", async cancellationToken =>
        {
            await release.Task.WaitAsync(TimeSpan.FromSeconds(5));
            return new[] { Item("GitHub", 1) };
        });
        var provider = CreateCachingProvider(inner, CreateCache());

        // Act
        var first = provider.SearchAsync("redis", CancellationToken.None);
        var second = provider.SearchAsync("redis", CancellationToken.None);
        release.SetResult();
        var results = await Task.WhenAll(first, second);

        // Assert
        Assert.Equal(1, inner.CallCount);
        Assert.All(results, result => Assert.Equal("GitHub item 1", Assert.Single(result.Items).Title));
    }

    [Fact]
    public async Task SearchAsync_ProviderFailsAfterEarlierSuccess_ReturnsLastGoodItemsAsStale()
    {
        // Arrange: succeeds once, then fails.
        var calls = 0;
        var inner = new FakeSearchProvider("GitHub", cancellationToken =>
        {
            calls++;
            if (calls == 1)
            {
                IReadOnlyList<SearchItem> items = new[] { Item("GitHub", 1) };
                return Task.FromResult(items);
            }

            return Task.FromException<IReadOnlyList<SearchItem>>(new HttpRequestException("boom"));
        });
        var cache = CreateCache();
        var logger = new FakeLogger<CachingSearchProvider>();
        var provider = CreateCachingProvider(inner, cache, logger);
        await provider.SearchAsync("redis", CancellationToken.None);

        // Simulates the normal entry expiring while the last good copy is still kept.
        await cache.RemoveAsync("search:GitHub:redis");

        // Act
        var result = await provider.SearchAsync("Redis", CancellationToken.None);

        // Assert
        Assert.Equal(2, inner.CallCount);
        Assert.True(result.IsStale);
        Assert.Equal("GitHub item 1", Assert.Single(result.Items).Title);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.IsType<HttpRequestException>(entry.Exception);
    }

    // Each test gets its own cache, so entries never leak between tests.
    private static HybridCache CreateCache()
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        var serviceProvider = services.BuildServiceProvider();
        return serviceProvider.GetRequiredService<HybridCache>();
    }

    private static CachingSearchProvider CreateCachingProvider(ISearchProvider inner, HybridCache cache, ILogger<CachingSearchProvider>? logger = null)
    {
        var options = Options.Create(new SearchCacheOptions
        {
            Expiration = TimeSpan.FromMinutes(5),
            StaleExpiration = TimeSpan.FromHours(12),
        });
        return new CachingSearchProvider(inner, cache, options, logger ?? NullLogger<CachingSearchProvider>.Instance);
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
