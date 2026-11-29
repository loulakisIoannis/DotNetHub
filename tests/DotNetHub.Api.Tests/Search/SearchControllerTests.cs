using DotNetHub.Api.Aggregation;
using DotNetHub.Api.Providers;
using DotNetHub.Api.Search;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace DotNetHub.Api.Tests.Search;

public class SearchControllerTests
{
    [Fact]
    public async Task Search_OneSourceFails_ReturnsMergedItemsAndStatusPerSource()
    {
        // Arrange
        var controller = CreateController(
            FakeSearchProvider.Returning("NuGet", Item("NuGet", 1), Item("NuGet", 2)),
            FakeSearchProvider.Throwing("GitHub", new HttpRequestException("boom")));

        // Act
        var result = await controller.Search(new SearchRequest { Query = "redis" }, CancellationToken.None);

        // Assert
        var response = Assert.IsType<SearchResponse>(result.Value);
        Assert.Equal(1, response.Page);
        Assert.Equal(20, response.PageSize);
        Assert.Equal(2, response.TotalCount);
        Assert.Equal(new[] { "NuGet item 1", "NuGet item 2" }, response.Items.Select(item => item.Title));
        Assert.Equal(
            new[]
            {
                new SourceSummary { Name = "NuGet", Status = SourceStatus.Success, ItemCount = 2 },
                new SourceSummary { Name = "GitHub", Status = SourceStatus.Failed, ItemCount = 0 },
            },
            response.Sources);
    }

    [Fact]
    public async Task Search_UnknownSource_ReturnsValidationProblemAndCallsNoProvider()
    {
        // Arrange
        var nuget = FakeSearchProvider.Returning("NuGet", Item("NuGet", 1));
        var github = FakeSearchProvider.Returning("GitHub", Item("GitHub", 1));
        var controller = CreateController(nuget, github);
        var request = new SearchRequest { Query = "redis", Sources = new[] { "githbu" } };

        // Act
        var result = await controller.Search(request, CancellationToken.None);

        // Assert: the 400 status is set by the running app's ProblemDetailsFactory, so it is checked end-to-end.
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        var problem = Assert.IsType<ValidationProblemDetails>(objectResult.Value);
        var message = Assert.Single(problem.Errors["sources"]);
        Assert.Contains("githbu", message);
        Assert.Contains("NuGet, GitHub", message);
        Assert.Equal(0, nuget.CallCount);
        Assert.Equal(0, github.CallCount);
    }

    [Fact]
    public async Task Search_KnownSourceInAnyCase_CallsOnlyThatProvider()
    {
        // Arrange
        var nuget = FakeSearchProvider.Returning("NuGet", Item("NuGet", 1));
        var github = FakeSearchProvider.Returning("GitHub", Item("GitHub", 1));
        var controller = CreateController(nuget, github);
        var request = new SearchRequest { Query = "redis", Sources = new[] { "github" } };

        // Act
        var result = await controller.Search(request, CancellationToken.None);

        // Assert
        var response = Assert.IsType<SearchResponse>(result.Value);
        Assert.Equal("GitHub", Assert.Single(response.Sources).Name);
        Assert.Equal(0, nuget.CallCount);
        Assert.Equal(1, github.CallCount);
    }

    [Fact]
    public async Task Search_Since_MeansMidnightUtc()
    {
        // Arrange: one item one second before midnight UTC (dropped), one exactly at midnight UTC (kept).
        var controller = CreateController(FakeSearchProvider.Returning(
            "GitHub",
            Item("GitHub", 1, lastActivity: new DateTimeOffset(2024, 12, 31, 23, 59, 59, TimeSpan.Zero)),
            Item("GitHub", 2, lastActivity: new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero))));
        var request = new SearchRequest { Query = "redis", Since = new DateOnly(2025, 1, 1) };

        // Act
        var result = await controller.Search(request, CancellationToken.None);

        // Assert
        var response = Assert.IsType<SearchResponse>(result.Value);
        Assert.Equal("GitHub item 2", Assert.Single(response.Items).Title);
    }

    private static SearchController CreateController(params ISearchProvider[] providers)
    {
        var aggregator = new SearchAggregator(providers, NullLogger<SearchAggregator>.Instance);
        return new SearchController(aggregator);
    }

    private static SearchItem Item(string source, int rank, DateTimeOffset? lastActivity = null)
    {
        return new SearchItem
        {
            Source = source,
            Rank = rank,
            Title = $"{source} item {rank}",
            Url = $"https://example.test/{source}/{rank}",
            LastActivityAt = lastActivity,
            Popularity = new Popularity { Metric = "stars", Value = 1 },
        };
    }
}
