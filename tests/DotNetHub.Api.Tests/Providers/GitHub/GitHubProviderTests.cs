using System.Net;
using DotNetHub.Api.Providers.GitHub;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Tests.Providers.GitHub;

public class GitHubProviderTests
{
    private const string BaseUrl = "https://api.github.test/";
    private const string EmptyResponse = """{ "total_count": 0, "incomplete_results": false, "items": [] }""";

    [Fact]
    public async Task SearchAsync_ValidResponse_MapsFieldsAndRanks()
    {
        // Arrange
        const string json = """
            {
              "total_count": 2,
              "incomplete_results": false,
              "items": [
                {
                  "full_name": "StackExchange/StackExchange.Redis",
                  "description": "General purpose Redis client",
                  "html_url": "https://github.com/StackExchange/StackExchange.Redis",
                  "owner": { "login": "StackExchange" },
                  "pushed_at": "2026-11-20T10:15:30Z",
                  "stargazers_count": 6100,
                  "topics": ["redis", "dotnet"]
                },
                {
                  "full_name": "someone/empty-repo",
                  "description": null,
                  "html_url": "https://github.com/someone/empty-repo",
                  "owner": { "login": "someone" },
                  "pushed_at": null,
                  "stargazers_count": 0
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
        Assert.Equal("GitHub", first.Source);
        Assert.Equal(1, first.Rank);
        Assert.Equal("StackExchange/StackExchange.Redis", first.Title);
        Assert.Equal("General purpose Redis client", first.Description);
        Assert.Equal("https://github.com/StackExchange/StackExchange.Redis", first.Url);
        Assert.Equal("StackExchange", first.Author);
        Assert.Equal(new DateTimeOffset(2026, 11, 20, 10, 15, 30, TimeSpan.Zero), first.LastActivityAt);
        Assert.Equal("stars", first.Popularity.Metric);
        Assert.Equal(6100, first.Popularity.Value);
        Assert.Equal(new[] { "redis", "dotnet" }, first.Tags);

        var second = items[1];
        Assert.Equal(2, second.Rank);
        Assert.Null(second.Description);
        Assert.Null(second.LastActivityAt);
        Assert.Empty(second.Tags);
    }

    [Fact]
    public async Task SearchAsync_Query_AppendsScopeAndEncodesIt()
    {
        // Arrange
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, EmptyResponse);
        var provider = CreateProvider(handler);

        // Act
        await provider.SearchAsync("c#", CancellationToken.None);

        // Assert
        Assert.Equal(
            $"{BaseUrl}search/repositories?q=c%23%20language%3AC%23%20archived%3Afalse&per_page=20",
            handler.LastRequest?.RequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task SearchAsync_WithToken_SendsBearerAndApiHeaders()
    {
        // Arrange
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, EmptyResponse);
        var provider = CreateProvider(handler, token: "test-token");

        // Act
        await provider.SearchAsync("redis", CancellationToken.None);

        // Assert
        Assert.NotNull(handler.LastRequest);
        var headers = handler.LastRequest.Headers;
        Assert.Equal("Bearer", headers.Authorization?.Scheme);
        Assert.Equal("test-token", headers.Authorization?.Parameter);
        Assert.Equal("application/vnd.github+json", Assert.Single(headers.Accept).MediaType);
        Assert.Equal("2026-03-10", Assert.Single(headers.GetValues("X-GitHub-Api-Version")));
    }

    [Fact]
    public async Task SearchAsync_WithoutToken_SendsNoAuthorizationHeader()
    {
        // Arrange
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, EmptyResponse);
        var provider = CreateProvider(handler, token: null);

        // Act
        await provider.SearchAsync("redis", CancellationToken.None);

        // Assert
        Assert.NotNull(handler.LastRequest);
        Assert.Null(handler.LastRequest.Headers.Authorization);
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
    public async Task SearchAsync_Forbidden_Throws()
    {
        // Arrange
        var provider = CreateProvider(new FakeHttpMessageHandler(HttpStatusCode.Forbidden, """{ "message": "API rate limit exceeded" }"""));

        // Act + Assert
        await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.SearchAsync("redis", CancellationToken.None));
    }

    private static GitHubProvider CreateProvider(FakeHttpMessageHandler handler, string? token = null)
    {
        var httpClient = new HttpClient(handler);
        var options = Options.Create(new GitHubOptions
        {
            BaseUrl = BaseUrl,
            Token = token,
            ScopeQualifier = "language:C# archived:false",
            FetchSize = 20,
        });
        return new GitHubProvider(httpClient, options, NullLogger<GitHubProvider>.Instance);
    }
}
