namespace DotNetHub.Api.Providers.NuGet;

internal sealed record NuGetSearchResponse(IReadOnlyList<NuGetPackage> Data);

internal sealed record NuGetPackage(
    string Id,
    string? Description,
    IReadOnlyList<string>? Authors,
    IReadOnlyList<string>? Tags,
    long TotalDownloads);
