using System.ComponentModel.DataAnnotations;

namespace DotNetHub.Api.Providers.GitHub;

public sealed class GitHubOptions
{
    public const string SectionName = "GitHub";

    [Required, Url]
    public string BaseUrl { get; init; } = string.Empty;

    public string? Token { get; init; }

    [Required]
    public string ScopeQualifier { get; init; } = string.Empty;

    [Range(1, 100)]
    public int FetchSize { get; init; }
}
