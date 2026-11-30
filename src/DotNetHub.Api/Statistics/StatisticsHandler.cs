using System.Diagnostics;

namespace DotNetHub.Api.Statistics;

// Times every outgoing request to one external API and records it in the store.
public sealed class StatisticsHandler : DelegatingHandler
{
    private readonly RequestStatisticsStore _store;
    private readonly string _apiName;

    public StatisticsHandler(RequestStatisticsStore store, string apiName)
    {
        _store = store;
        _apiName = apiName;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var startTimestamp = Stopwatch.GetTimestamp();

        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        finally
        {
            // Failures and timeouts are recorded too: they were sent, and they are often the slowest.
            _store.Record(_apiName, Stopwatch.GetElapsedTime(startTimestamp));
        }
    }
}
