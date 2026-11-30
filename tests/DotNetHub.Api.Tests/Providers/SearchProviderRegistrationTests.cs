using System.Net;
using DotNetHub.Api.Providers;
using DotNetHub.Api.Statistics;
using DotNetHub.Api.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Tests.Providers;

public class SearchProviderRegistrationTests
{
    private const string SourceName = "Test";

    // Proves the statistics handler sits inside the resilience handler:
    // a retried request is recorded once per attempt, not once per search.
    [Fact]
    public async Task AddSearchProvider_RetriedRequest_RecordsEachAttempt()
    {
        // Arrange
        var upstream = new ScriptedHttpMessageHandler();
        upstream.ThenReturn(HttpStatusCode.ServiceUnavailable);
        upstream.ThenReturn(HttpStatusCode.OK);
        var store = CreateStore();
        var provider = CreateProvider(store, upstream);

        // Act
        await provider.SearchAsync("redis", CancellationToken.None);

        // Assert
        Assert.Equal(2, upstream.CallCount);
        var statistics = Assert.Single(store.GetSnapshot());
        Assert.Equal(SourceName, statistics.Name);
        Assert.Equal(2, statistics.TotalRequests);
    }

    private static TestSearchProvider CreateProvider(RequestStatisticsStore store, ScriptedHttpMessageHandler upstream)
    {
        // No retry delay so the test runs fast; the other resilience values keep the library defaults.
        var settings = new Dictionary<string, string?>
        {
            ["Resilience:Retry:Delay"] = "00:00:00",
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(store);
        services.AddSearchProvider<TestSearchProvider, TestSearchOptions>(SourceName, SourceName)
            .ConfigurePrimaryHttpMessageHandler(() => upstream);

        var serviceProvider = services.BuildServiceProvider();
        return serviceProvider.GetRequiredService<TestSearchProvider>();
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

    public sealed class TestSearchOptions
    {
    }

    // The smallest typed client: one GET through the HttpClient that AddSearchProvider builds.
    public sealed class TestSearchProvider : ISearchProvider
    {
        private readonly HttpClient _httpClient;

        public TestSearchProvider(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public string Name => SourceName;

        public async Task<ProviderResult> SearchAsync(string query, CancellationToken cancellationToken)
        {
            using (var response = await _httpClient.GetAsync("https://upstream.test/search", cancellationToken))
            {
                return new ProviderResult { Items = new List<SearchItem>() };
            }
        }
    }
}
