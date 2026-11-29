using DotNetHub.Api.Aggregation;
using Microsoft.AspNetCore.Mvc;

namespace DotNetHub.Api.Search;

[ApiController]
[Route("api/search")]
public sealed class SearchController(SearchAggregator aggregator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SearchResponse>> Search([FromQuery] SearchRequest request, CancellationToken cancellationToken)
    {
        var sourcesError = ValidateSources(request.Sources);
        if (sourcesError is not null)
        {
            ModelState.AddModelError(nameof(SearchRequest.Sources), sourcesError);
            return ValidationProblem();
        }

        var results = await aggregator.SearchAsync(request.Query.Trim(), request.Sources, cancellationToken);
        var merged = ResultMerger.Merge(results, ToMidnightUtc(request.Since), request.Sort, request.Page, request.PageSize);
        var summaries = results.Select(r => new SourceSummary(r.Source, r.Status, r.Items.Count)).ToList();

        return new SearchResponse(request.Page, request.PageSize, merged.TotalCount, summaries, merged.Items);
    }

    private string? ValidateSources(string[]? sources)
    {
        var unknown = (sources ?? [])
            .Where(s => !aggregator.SourceNames.Contains(s, StringComparer.OrdinalIgnoreCase))
            .ToList();

        return unknown.Count == 0
            ? null
            : $"Unknown source(s): {string.Join(", ", unknown)}. Valid sources: {string.Join(", ", aggregator.SourceNames)}.";
    }

    // A date-only filter means midnight UTC, so the same URL gives the same result on any server.
    private static DateTimeOffset? ToMidnightUtc(DateOnly? date) =>
        date.HasValue ? new DateTimeOffset(date.Value, TimeOnly.MinValue, TimeSpan.Zero) : null;
}
