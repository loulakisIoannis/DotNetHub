using System.ComponentModel.DataAnnotations;

namespace DotNetHub.Api.Providers;

public sealed class SearchCacheOptions
{
    public const string SectionName = "Cache";

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Expiration { get; init; }
}
