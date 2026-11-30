using System.Net;
using DotNetHub.Api.Providers.StackExchange;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Tests.Providers.StackExchange;

public class StackExchangeProviderTests
{
    private const string BaseUrl = "https://api.stackexchange.test/";
    private const string EmptyResponse = """{ "items": [], "has_more": false, "quota_remaining": 299 }""";

    [Fact]
    public async Task SearchAsync_ValidResponse_MapsFieldsAndRanks()
    {
        // Arrange
        const string json = """
            {
              "items": [
                {
                  "title": "Why doesn&#39;t Redis &amp; C# work?",
                  "link": "https://stackoverflow.com/questions/1/why-doesnt-redis-c-work",
                  "owner": { "display_name": "O&#39;Brien" },
                  "last_activity_date": 1735689600,
                  "score": -3,
                  "tags": ["c#", "redis"]
                },
                {
                  "title": "Second question",
                  "link": "https://stackoverflow.com/questions/2/second-question",
                  "last_activity_date": 1735689600,
                  "score": 12
                }
              ],
              "has_more": true,
              "quota_remaining": 298
            }
            """;
        var provider = CreateProvider(new FakeHttpMessageHandler(HttpStatusCode.OK, json));

        // Act
        var result = await provider.SearchAsync("redis", CancellationToken.None);
        var items = result.Items;

        // Assert
        Assert.Equal(2, items.Count);

        var first = items[0];
        Assert.Equal("StackOverflow", first.Source);
        Assert.Equal(1, first.Rank);
        Assert.Equal("Why doesn't Redis & C# work?", first.Title);
        Assert.Null(first.Description);
        Assert.Equal("https://stackoverflow.com/questions/1/why-doesnt-redis-c-work", first.Url);
        Assert.Equal("O'Brien", first.Author);
        Assert.Equal(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), first.LastActivityAt);
        Assert.Equal("votes", first.Popularity.Metric);
        Assert.Equal(-3, first.Popularity.Value);
        Assert.Equal(new[] { "c#", "redis" }, first.Tags);

        var second = items[1];
        Assert.Equal(2, second.Rank);
        Assert.Null(second.Author);
        Assert.Empty(second.Tags);
    }

    [Fact]
    public async Task SearchAsync_WithoutKey_BuildsUrlWithVersionAndEncodedTag()
    {
        // Arrange
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, EmptyResponse);
        var provider = CreateProvider(handler, key: null);

        // Act
        await provider.SearchAsync("asp.net core", CancellationToken.None);

        // Assert
        Assert.Equal(
            $"{BaseUrl}2.3/search/advanced?q=asp.net%20core&tagged=c%23&site=stackoverflow"
                + "&sort=relevance&order=desc&pagesize=20",
            handler.LastRequest?.RequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task SearchAsync_WithKey_AppendsKeyToQuery()
    {
        // Arrange
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, EmptyResponse);
        var provider = CreateProvider(handler, key: "test-key");

        // Act
        await provider.SearchAsync("redis", CancellationToken.None);

        // Assert
        Assert.EndsWith("&key=test-key", handler.LastRequest?.RequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task SearchAsync_EmptyItems_ReturnsEmptyList()
    {
        // Arrange
        var provider = CreateProvider(new FakeHttpMessageHandler(HttpStatusCode.OK, EmptyResponse));

        // Act
        var result = await provider.SearchAsync("nothing-matches", CancellationToken.None);
        var items = result.Items;

        // Assert
        Assert.Empty(items);
    }

    [Fact]
    public async Task SearchAsync_BadRequest_Throws()
    {
        // Arrange
        var provider = CreateProvider(new FakeHttpMessageHandler(
            HttpStatusCode.BadRequest,
            """{ "error_id": 400, "error_name": "bad_parameter", "error_message": "sort" }"""));

        // Act + Assert
        await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.SearchAsync("redis", CancellationToken.None));
    }

    private static StackExchangeProvider CreateProvider(FakeHttpMessageHandler handler, string? key = null)
    {
        var httpClient = new HttpClient(handler);
        var options = Options.Create(new StackExchangeOptions
        {
            BaseUrl = BaseUrl,
            Key = key,
            Site = "stackoverflow",
            Tag = "c#",
            FetchSize = 20,
        });
        return new StackExchangeProvider(httpClient, options);
    }
}
