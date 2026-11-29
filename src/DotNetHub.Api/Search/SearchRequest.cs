using System.ComponentModel.DataAnnotations;
using DotNetHub.Api.Aggregation;

namespace DotNetHub.Api.Search;

public sealed class SearchRequest
{
    [Required, StringLength(100)]
    public string Query { get; init; } = string.Empty;

    public string[]? Sources { get; init; }

    public DateOnly? Since { get; init; }

    public SearchSort Sort { get; init; } = SearchSort.Relevance;

    // The cap keeps (Page - 1) * PageSize far from int overflow; results end long before page 1000.
    [Range(1, 1000)]
    public int Page { get; init; } = 1;

    [Range(1, 50)]
    public int PageSize { get; init; } = 20;
}
