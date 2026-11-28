using System.ComponentModel.DataAnnotations;

namespace DotNetHub.Api.Providers.StackExchange;

public sealed class StackExchangeOptions
{
    public const string SectionName = "StackExchange";

    // Keep the trailing slash, otherwise relative request paths replace the last segment.
    [Required, Url]
    public string BaseUrl { get; init; } = string.Empty;

    public string? Key { get; init; }

    [Required]
    public string Site { get; init; } = string.Empty;

    // A single tag: the API combines multiple tags with AND, not OR.
    [Required]
    public string Tag { get; init; } = string.Empty;

    [Range(1, 100)]
    public int FetchSize { get; init; }
}
