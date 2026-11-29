using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace DotNetHub.Api.Providers;

public static class SearchProviderResilience
{
    public const string SectionName = "Resilience";

    // Timeout, retry and circuit breaker values come from appsettings;
    // which failures are retried or counted by the breaker is decided here.
    public static IHttpStandardResiliencePipelineBuilder AddSearchResilience(this IHttpClientBuilder builder)
    {
        var pipelineBuilder = builder.AddStandardResilienceHandler();

        pipelineBuilder.Configure((options, serviceProvider) =>
        {
            var section = serviceProvider.GetRequiredService<IConfiguration>().GetSection(SectionName);

            // Without the section the library defaults (30s total, 3 retries) would apply silently.
            if (!section.Exists())
            {
                throw new InvalidOperationException($"Missing '{SectionName}' configuration section.");
            }

            section.Bind(options);

            options.Retry.ShouldHandle = arguments =>
            {
                return ValueTask.FromResult(ShouldRetry(arguments.Outcome));
            };
            options.CircuitBreaker.ShouldHandle = arguments =>
            {
                return ValueTask.FromResult(CountsAsFailure(arguments.Outcome));
            };
        });

        return pipelineBuilder;
    }

    // A rate limit (429) does not lift within our time budget, so a retry only burns more quota.
    private static bool ShouldRetry(Outcome<HttpResponseMessage> outcome)
    {
        if (HasStatusCode(outcome, HttpStatusCode.TooManyRequests))
        {
            return false;
        }

        return HttpClientResiliencePredicates.IsTransient(outcome);
    }

    // Rate limits (429, or 403 from GitHub) repeat, so they should open the breaker.
    // Other 4xx belong to one request and must not block the source for everyone.
    private static bool CountsAsFailure(Outcome<HttpResponseMessage> outcome)
    {
        if (HasStatusCode(outcome, HttpStatusCode.Forbidden) || HasStatusCode(outcome, HttpStatusCode.TooManyRequests))
        {
            return true;
        }

        return HttpClientResiliencePredicates.IsTransient(outcome);
    }

    private static bool HasStatusCode(Outcome<HttpResponseMessage> outcome, HttpStatusCode statusCode)
    {
        return outcome.Result is not null && outcome.Result.StatusCode == statusCode;
    }
}
