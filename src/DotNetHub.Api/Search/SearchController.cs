using DotNetHub.Api.Aggregation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DotNetHub.Api.Search;

[Authorize]
[ApiController]
[Route("api/search")]
public sealed class SearchController : ControllerBase
{
    private readonly SearchAggregator _aggregator;

    public SearchController(SearchAggregator aggregator)
    {
        _aggregator = aggregator;
    }

    [HttpGet]
    [EndpointSummary("Search NuGet, GitHub and Stack Overflow in one call.")]
    [ProducesResponseType(typeof(SearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<SearchResponse>> Search([FromQuery] SearchRequest request, CancellationToken cancellationToken)
    {
        var sourcesError = ValidateSources(request.Sources);
        if (sourcesError is not null)
        {
            ModelState.AddModelError("sources", sourcesError);
            return ValidationProblem();
        }

        var results = await _aggregator.SearchAsync(request.Query.Trim(), request.Sources, cancellationToken);
        var merged = ResultMerger.Merge(results, ToMidnightUtc(request.Since), request.Sort, request.Page, request.PageSize);
        var summaries = results
            .Select(result => new SourceSummary
            {
                Name = result.Source,
                Status = result.Status,
                ItemCount = result.Items.Count,
            })
            .ToList();

        return new SearchResponse
        {
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = merged.TotalCount,
            Sources = summaries,
            Items = merged.Items,
        };
    }

    private string? ValidateSources(string[]? sources)
    {
        if (sources is null)
        {
            return null;
        }

        var unknown = sources
            .Where(source => !_aggregator.SourceNames.Contains(source, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (unknown.Count == 0)
        {
            return null;
        }

        return $"Unknown source(s): {string.Join(", ", unknown)}. Valid sources: {string.Join(", ", _aggregator.SourceNames)}.";
    }

    // A date-only filter means midnight UTC, so the same URL gives the same result on any server.
    private static DateTimeOffset? ToMidnightUtc(DateOnly? date)
    {
        if (date is null)
        {
            return null;
        }

        return new DateTimeOffset(date.Value, TimeOnly.MinValue, TimeSpan.Zero);
    }
}
