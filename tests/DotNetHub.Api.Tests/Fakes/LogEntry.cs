using Microsoft.Extensions.Logging;

namespace DotNetHub.Api.Tests.Fakes;

public sealed record LogEntry
{
    public required LogLevel Level { get; init; }

    public required string Message { get; init; }

    public Exception? Exception { get; init; }
}
