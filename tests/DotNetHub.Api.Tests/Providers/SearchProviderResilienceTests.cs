using System.Net;
using DotNetHub.Api.Providers;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly.CircuitBreaker;

namespace DotNetHub.Api.Tests.Providers;

public class SearchProviderResilienceTests
{
    private const string ClientName = "test";
    private const string Url = "https://upstream.test/search";

    // Same shape as appsettings, but no retry delay and a short attempt timeout so the tests run fast.
    private static readonly Dictionary<string, string?> TestSettings = new Dictionary<string, string?>
    {
        ["Resilience:AttemptTimeout:Timeout"] = "00:00:00.200",
        ["Resilience:TotalRequestTimeout:Timeout"] = "00:00:05",
        ["Resilience:Retry:MaxRetryAttempts"] = "2",
        ["Resilience:Retry:Delay"] = "00:00:00",
        ["Resilience:CircuitBreaker:FailureRatio"] = "0.5",
        ["Resilience:CircuitBreaker:MinimumThroughput"] = "5",
        ["Resilience:CircuitBreaker:SamplingDuration"] = "00:00:30",
        ["Resilience:CircuitBreaker:BreakDuration"] = "00:00:30",
    };

    [Fact]
    public async Task Send_TransientErrorThenSuccess_Retries()
    {
        // Arrange
        var handler = new ScriptedHttpMessageHandler();
        handler.ThenReturn(HttpStatusCode.ServiceUnavailable);
        handler.ThenReturn(HttpStatusCode.OK);
        var client = CreateClient(handler);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task Send_PersistentTransientError_StopsAfterTwoRetries()
    {
        // Arrange
        var handler = new ScriptedHttpMessageHandler();
        handler.ThenReturn(HttpStatusCode.ServiceUnavailable);
        var client = CreateClient(handler);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(3, handler.CallCount);
    }

    [Fact]
    public async Task Send_NetworkErrorThenSuccess_Retries()
    {
        // Arrange
        var handler = new ScriptedHttpMessageHandler();
        handler.ThenThrow(new HttpRequestException("Connection refused"));
        handler.ThenReturn(HttpStatusCode.OK);
        var client = CreateClient(handler);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task Send_HangingAttempt_TimesOutAndRetries()
    {
        // Arrange
        var handler = new ScriptedHttpMessageHandler();
        handler.ThenHang();
        handler.ThenReturn(HttpStatusCode.OK);
        var client = CreateClient(handler);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, handler.CallCount);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Send_ClientError_DoesNotRetry(HttpStatusCode statusCode)
    {
        // Arrange
        var handler = new ScriptedHttpMessageHandler();
        handler.ThenReturn(statusCode);
        var client = CreateClient(handler);

        // Act
        var response = await client.GetAsync(Url);

        // Assert
        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task Send_RepeatedRateLimit_OpensCircuitWithoutCallingUpstream()
    {
        // Arrange
        var handler = new ScriptedHttpMessageHandler();
        handler.ThenReturn(HttpStatusCode.Forbidden);
        var client = CreateClient(handler);

        // Five failures reach the minimum throughput at a 100% failure ratio.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.GetAsync(Url);
        }

        // Act + Assert
        await Assert.ThrowsAsync<BrokenCircuitException>(() => client.GetAsync(Url));
        Assert.Equal(5, handler.CallCount);
    }

    [Fact]
    public async Task Send_RepeatedNotFound_DoesNotOpenCircuit()
    {
        // Arrange
        var handler = new ScriptedHttpMessageHandler();
        handler.ThenReturn(HttpStatusCode.NotFound);
        var client = CreateClient(handler);

        // Act
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var response = await client.GetAsync(Url);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        // Assert
        Assert.Equal(10, handler.CallCount);
    }

    // Each test builds its own container, so circuit breaker state is not shared between tests.
    private static HttpClient CreateClient(ScriptedHttpMessageHandler handler)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(TestSettings)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddHttpClient(ClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler)
            .AddSearchResilience();

        var serviceProvider = services.BuildServiceProvider();
        var factory = serviceProvider.GetRequiredService<IHttpClientFactory>();
        return factory.CreateClient(ClientName);
    }
}
