using DotNetHub.Api.Caching;
using DotNetHub.Api.Statistics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Providers;

public static class SearchProviderRegistration
{
    // Everything a provider needs: validated options, a typed HttpClient with resilience and statistics,
    // and registration as ISearchProvider (wrapped in the cache) so the aggregator picks it up.
    public static IHttpClientBuilder AddSearchProvider<TProvider, TOptions>(this IServiceCollection services, string sectionName, string sourceName)
        where TProvider : class, ISearchProvider
        where TOptions : class
    {
        services.AddOptions<TOptions>()
            .BindConfiguration(sectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var httpClientBuilder = services.AddHttpClient<TProvider>();
        httpClientBuilder.AddSearchResilience();

        httpClientBuilder.AddHttpMessageHandler(serviceProvider =>
        {
            var store = serviceProvider.GetRequiredService<RequestStatisticsStore>();
            return new StatisticsHandler(store, sourceName);
        });

        services.AddTransient<ISearchProvider>(serviceProvider =>
        {
            var provider = serviceProvider.GetRequiredService<TProvider>();
            var cache = serviceProvider.GetRequiredService<HybridCache>();
            var cacheOptions = serviceProvider.GetRequiredService<IOptions<SearchCacheOptions>>();
            var logger = serviceProvider.GetRequiredService<ILogger<CachingSearchProvider>>();
            return new CachingSearchProvider(provider, cache, cacheOptions, logger);
        });

        return httpClientBuilder;
    }
}
