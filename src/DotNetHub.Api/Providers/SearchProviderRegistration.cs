namespace DotNetHub.Api.Providers;

public static class SearchProviderRegistration
{
    // Everything a provider needs: validated options, a typed HttpClient with resilience,
    // and registration as ISearchProvider so the aggregator picks it up.
    public static IHttpClientBuilder AddSearchProvider<TProvider, TOptions>(this IServiceCollection services, string sectionName)
        where TProvider : class, ISearchProvider
        where TOptions : class
    {
        services.AddOptions<TOptions>()
            .BindConfiguration(sectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Registered by its own type so each provider gets its own named HttpClient;
        // ISearchProvider then forwards to it.
        var httpClientBuilder = services.AddHttpClient<TProvider>();
        httpClientBuilder.AddSearchResilience();
        services.AddTransient<ISearchProvider>(serviceProvider => serviceProvider.GetRequiredService<TProvider>());

        return httpClientBuilder;
    }
}
