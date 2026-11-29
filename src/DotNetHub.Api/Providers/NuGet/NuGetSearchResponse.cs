namespace DotNetHub.Api.Providers.NuGet;

internal sealed record NuGetSearchResponse
{
    public required IReadOnlyList<NuGetPackage> Data { get; init; }
}

internal sealed record NuGetPackage
{
    public required string Id { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<string>? Authors { get; init; }

    public IReadOnlyList<string>? Tags { get; init; }

    public required long TotalDownloads { get; init; }
}
