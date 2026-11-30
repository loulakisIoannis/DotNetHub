using Microsoft.Extensions.Logging;

namespace DotNetHub.Api.Tests.Fakes;

// Keeps every log entry, so a test can check what was logged and at which level.
public sealed class FakeLogger<T> : ILogger<T>
{
    public List<LogEntry> Entries { get; } = new List<LogEntry>();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        Entries.Add(new LogEntry
        {
            Level = logLevel,
            Message = formatter(state, exception),
            Exception = exception,
        });
    }
}
