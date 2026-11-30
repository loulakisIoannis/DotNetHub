namespace DotNetHub.Api.Providers;

public sealed record ProviderResult
{
    public required IReadOnlyList<SearchItem> Items { get; init; }

    // True when the source failed and these are its last good results from the cache.
    public bool IsStale { get; init; }
}
