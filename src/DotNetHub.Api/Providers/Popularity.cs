namespace DotNetHub.Api.Providers;

public sealed record Popularity
{
    public required string Metric { get; init; }

    public required long Value { get; init; }
}
