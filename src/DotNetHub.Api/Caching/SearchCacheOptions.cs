using System.ComponentModel.DataAnnotations;

namespace DotNetHub.Api.Caching;

public sealed class SearchCacheOptions
{
    public const string SectionName = "Cache";

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Expiration { get; init; }

    // How long the last good results stay available as a fallback when a source fails.
    [Range(typeof(TimeSpan), "00:00:01", "23:59:59")]
    public TimeSpan StaleExpiration { get; init; }
}
