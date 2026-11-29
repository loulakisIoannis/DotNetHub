using DotNetHub.Api.Providers;

namespace DotNetHub.Api.Tests.Fakes;

// Replaces a real provider: runs the given behaviour and counts calls.
internal sealed class FakeSearchProvider(
    string name,
    Func<CancellationToken, Task<IReadOnlyList<SearchItem>>> search) : ISearchProvider
{
    public string Name => name;

    public int CallCount { get; private set; }

    public Task<IReadOnlyList<SearchItem>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        CallCount++;
        return search(cancellationToken);
    }
}
