using DotNetHub.Api.Aggregation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace DotNetHub.Api.Search;

// Explicit names keep the OpenAPI document and error keys camelCase like the documented query string.
public sealed class SearchRequest
{
    [FromQuery(Name = "query")]
    [BindRequired, Required, StringLength(100)]
    [Description("Search term, e.g. redis.")]
    public string Query { get; init; } = string.Empty;

    [FromQuery(Name = "sources")]
    [Description("Repeat to choose: sources=nuget&sources=github. Omit for all.")]
    public string[]? Sources { get; init; }

    [FromQuery(Name = "since")]
    [Description("Only items active on or after this date (yyyy-MM-dd).")]
    public DateOnly? Since { get; init; }

    [FromQuery(Name = "sort")]
    [Description("popularity ranks each source by its own metric (downloads, stars, votes).")]
    public SearchSort Sort { get; init; } = SearchSort.Relevance;

    // The cap keeps (Page - 1) * PageSize far from int overflow; results end long before page 1000.
    [FromQuery(Name = "page")]
    [Range(1, 1000)]
    public int Page { get; init; } = 1;

    [FromQuery(Name = "pageSize")]
    [Range(1, 50)]
    public int PageSize { get; init; } = 20;
}
