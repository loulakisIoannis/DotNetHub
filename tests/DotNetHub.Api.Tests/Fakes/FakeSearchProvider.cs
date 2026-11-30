using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Tests.Fakes;

// Replaces a real provider: runs the given behaviour and counts calls.
internal sealed class FakeSearchProvider : ISearchProvider
{
    private readonly string _name;
    private readonly Func<CancellationToken, Task<IReadOnlyList<SearchItem>>> _search;
    private readonly bool _isStale;

    // Most tests use the named factory methods below; this constructor is for custom behaviour.
    public FakeSearchProvider(string name, Func<CancellationToken, Task<IReadOnlyList<SearchItem>>> search)
        : this(name, search, isStale: false)
    {
    }

    private FakeSearchProvider(string name, Func<CancellationToken, Task<IReadOnlyList<SearchItem>>> search, bool isStale)
    {
        _name = name;
        _search = search;
        _isStale = isStale;
    }

    public string Name => _name;

    public int CallCount { get; private set; }

    public Task<ProviderResult> SearchAsync(string query, CancellationToken cancellationToken)
    {
        CallCount++;

        // Called outside the async helper, so a synchronous throw still escapes synchronously.
        var search = _search(cancellationToken);
        return ToResultAsync(search);
    }

    public static FakeSearchProvider Returning(string name, params SearchItem[] items)
    {
        IReadOnlyList<SearchItem> result = items;
        return new FakeSearchProvider(name, cancellationToken => Task.FromResult(result));
    }

    // Like the cache returning last good results after the source failed.
    public static FakeSearchProvider ReturningStale(string name, params SearchItem[] items)
    {
        IReadOnlyList<SearchItem> result = items;
        return new FakeSearchProvider(name, cancellationToken => Task.FromResult(result), isStale: true);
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

    private async Task<ProviderResult> ToResultAsync(Task<IReadOnlyList<SearchItem>> search)
    {
        var items = await search;
        return new ProviderResult { Items = items, IsStale = _isStale };
    }
}
