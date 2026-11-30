using System.ComponentModel.DataAnnotations;

namespace DotNetHub.Api.Providers.NuGet;

public sealed class NuGetOptions
{
    public const string SectionName = "NuGet";

    // Configured directly instead of discovered from the service index:
    // saves a cold-start call and one more point of failure.
    [Required, Url]
    public string SearchUrl { get; init; } = string.Empty;

    // Trailing slash required: the package id is appended directly.
    [Required, Url]
    public string PackageBaseUrl { get; init; } = string.Empty;

    [Range(1, 100)]
    public int FetchSize { get; init; }
}
