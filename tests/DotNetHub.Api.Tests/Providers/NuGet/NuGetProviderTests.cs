using System.Net;
using DotNetHub.Api.Providers.NuGet;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Tests.Providers.NuGet;

public class NuGetProviderTests
{
    private const string SearchUrl = "https://nuget.test/query";
    private const string PackageBaseUrl = "https://packages.test/";
    private const string EmptyResponse = """{ "totalHits": 0, "data": [] }""";

    [Fact]
    public async Task SearchAsync_ValidResponse_MapsFieldsAndRanks()
    {
        // Arrange
        const string json = """
            {
              "totalHits": 2,
              "data": [
                {
                  "id": "StackExchange.Redis",
                  "description": "High performance Redis client",
                  "authors": ["Stack Exchange, Inc.", "marc.gravell"],
                  "tags": ["redis", "cache"],
                  "totalDownloads": 5000000000
                },
                {
                  "id": "Empty.Package",
                  "description": "",
                  "authors": [],
                  "totalDownloads": 7
                }
              ]
            }
            """;
        var provider = CreateProvider(new FakeHttpMessageHandler(HttpStatusCode.OK, json));

        // Act
        var result = await provider.SearchAsync("redis", CancellationToken.None);
        var items = result.Items;

        // Assert
        Assert.Equal(2, items.Count);

        var first = items[0];
        Assert.Equal("NuGet", first.Source);
        Assert.Equal(1, first.Rank);
        Assert.Equal("StackExchange.Redis", first.Title);
        Assert.Equal("High performance Redis client", first.Description);
        Assert.Equal("https://packages.test/StackExchange.Redis", first.Url);
        Assert.Equal("Stack Exchange, Inc., marc.gravell", first.Author);
        Assert.Null(first.LastActivityAt);
        Assert.Equal("downloads", first.Popularity.Metric);
        Assert.Equal(5_000_000_000, first.Popularity.Value); // above int.MaxValue
        Assert.Equal(new[] { "redis", "cache" }, first.Tags);

        var second = items[1];
        Assert.Equal(2, second.Rank);
        Assert.Null(second.Description);
        Assert.Null(second.Author);
        Assert.Empty(second.Tags);
    }

    [Theory]
    [InlineData("c#", "c%23")]
    [InlineData("asp.net core", "asp.net%20core")]
    public async Task SearchAsync_Query_EncodesQueryAndSendsFetchSize(string query, string encodedQuery)
    {
        // Arrange
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, EmptyResponse);
        var provider = CreateProvider(handler);

        // Act
        await provider.SearchAsync(query, CancellationToken.None);

        // Assert
        Assert.Equal(
            $"{SearchUrl}?q={encodedQuery}&take=20&prerelease=false&semVerLevel=2.0.0",
            handler.LastRequest?.RequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task SearchAsync_EmptyData_ReturnsEmptyList()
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
    public async Task SearchAsync_ServerError_Throws()
    {
        // Arrange
        var provider = CreateProvider(new FakeHttpMessageHandler(HttpStatusCode.InternalServerError, ""));

        // Act + Assert
        await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.SearchAsync("redis", CancellationToken.None));
    }

    private static NuGetProvider CreateProvider(FakeHttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler);
        var options = Options.Create(new NuGetOptions
        {
            SearchUrl = SearchUrl,
            PackageBaseUrl = PackageBaseUrl,
            FetchSize = 20,
        });
        return new NuGetProvider(httpClient, options);
    }
}
