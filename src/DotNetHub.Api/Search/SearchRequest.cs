using System.ComponentModel.DataAnnotations;
using DotNetHub.Api.Aggregation;
using Microsoft.AspNetCore.Mvc;

namespace DotNetHub.Api.Search;

// Explicit names keep the OpenAPI document and error keys camelCase like the documented query string.
public sealed class SearchRequest
{
    [FromQuery(Name = "query")]
    [Required, StringLength(100)]
    public string Query { get; init; } = string.Empty;

    [FromQuery(Name = "sources")]
    public string[]? Sources { get; init; }

    [FromQuery(Name = "since")]
    public DateOnly? Since { get; init; }

    [FromQuery(Name = "sort")]
    public SearchSort Sort { get; init; } = SearchSort.Relevance;

    // The cap keeps (Page - 1) * PageSize far from int overflow; results end long before page 1000.
    [FromQuery(Name = "page")]
    [Range(1, 1000)]
    public int Page { get; init; } = 1;

    [FromQuery(Name = "pageSize")]
    [Range(1, 50)]
    public int PageSize { get; init; } = 20;
}
