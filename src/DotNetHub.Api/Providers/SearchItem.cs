namespace DotNetHub.Api.Providers;

public sealed record SearchItem
{
    public required string Source { get; init; }

    // Position within this source's results (1 = most relevant); not comparable across sources.
    public required int Rank { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public required string Url { get; init; }

    public string? Author { get; init; }

    public DateTimeOffset? LastActivityAt { get; init; }

    public required Popularity Popularity { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
}
