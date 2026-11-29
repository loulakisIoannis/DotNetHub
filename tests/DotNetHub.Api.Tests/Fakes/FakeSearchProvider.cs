using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Tests.Fakes;

// Replaces a real provider: runs the given behaviour and counts calls.
internal sealed class FakeSearchProvider : ISearchProvider
{
    private readonly string _name;
    private readonly Func<CancellationToken, Task<IReadOnlyList<SearchItem>>> _search;

    // Most tests use the named factory methods below; this constructor is for custom behaviour.
    public FakeSearchProvider(string name, Func<CancellationToken, Task<IReadOnlyList<SearchItem>>> search)
    {
        _name = name;
        _search = search;
    }

    public string Name => _name;

    public int CallCount { get; private set; }

    public Task<IReadOnlyList<SearchItem>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        CallCount++;
        return _search(cancellationToken);
    }

    public static FakeSearchProvider Returning(string name, params SearchItem[] items)
    {
        IReadOnlyList<SearchItem> result = items;
        return new FakeSearchProvider(name, cancellationToken => Task.FromResult(result));
    }

    // Throws before any Task exists, like a provider that fails while building its request.
    public static FakeSearchProvider Throwing(string name, Exception exception)
    {
        return new FakeSearchProvider(name, cancellationToken => throw exception);
    }

    // Returns a Task that has already failed, like a provider whose HTTP call failed.
    public static FakeSearchProvider Failing(string name, Exception exception)
    {
        return new FakeSearchProvider(name, cancellationToken => Task.FromException<IReadOnlyList<SearchItem>>(exception));
    }

    public static FakeSearchProvider WaitingForCancellation(string name)
    {
        return new FakeSearchProvider(name, async cancellationToken =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return Array.Empty<SearchItem>();
        });
    }
}
