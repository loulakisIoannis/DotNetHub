using System.Net;

namespace DotNetHub.Api.Tests.Fakes;

// Replaces the network with a script: one step per call, and the last step repeats once the script runs out.
internal sealed class ScriptedHttpMessageHandler : HttpMessageHandler
{
    private readonly List<Func<CancellationToken, Task<HttpResponseMessage>>> _steps = new List<Func<CancellationToken, Task<HttpResponseMessage>>>();

    public int CallCount { get; private set; }

    public void ThenReturn(HttpStatusCode statusCode)
    {
        _steps.Add(cancellationToken =>
        {
            return Task.FromResult(new HttpResponseMessage(statusCode));
        });
    }

    public void ThenThrow(Exception exception)
    {
        _steps.Add(cancellationToken =>
        {
            return Task.FromException<HttpResponseMessage>(exception);
        });
    }

    // Never answers; only cancellation (e.g. a timeout) ends the wait.
    public void ThenHang()
    {
        _steps.Add(async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var stepIndex = Math.Min(CallCount, _steps.Count - 1);
        CallCount++;
        return _steps[stepIndex](cancellationToken);
    }
}
