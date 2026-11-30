using System.Net;
using DotNetHub.Api.Statistics;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Tests.Statistics;

public class StatisticsHandlerTests
{
    private const string Url = "https://upstream.test/search";

    [Fact]
    public async Task Send_Response_RecordsOneRequest()
    {
        // Arrange
        var upstream = new ScriptedHttpMessageHandler();
        upstream.ThenReturn(HttpStatusCode.OK);
        var store = CreateStore();
        var client = CreateClient(store, upstream);

        // Act
        await client.GetAsync(Url);

        // Assert
        var statistics = Assert.Single(store.GetSnapshot());
        Assert.Equal("GitHub", statistics.Name);
        Assert.Equal(1, statistics.TotalRequests);
    }

    [Fact]
    public async Task Send_UpstreamThrows_RecordsAndRethrows()
    {
        // Arrange
        var upstream = new ScriptedHttpMessageHandler();
        upstream.ThenThrow(new HttpRequestException("Connection refused"));
        var store = CreateStore();
        var client = CreateClient(store, upstream);

        // Act + Assert
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(Url));
        var statistics = Assert.Single(store.GetSnapshot());
        Assert.Equal(1, statistics.TotalRequests);
    }

    private static HttpClient CreateClient(RequestStatisticsStore store, HttpMessageHandler upstream)
    {
        var handler = new StatisticsHandler(store, "GitHub");
        handler.InnerHandler = upstream;
        return new HttpClient(handler);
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
}
