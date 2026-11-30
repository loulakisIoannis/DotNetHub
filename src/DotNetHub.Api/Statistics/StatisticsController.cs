using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DotNetHub.Api.Statistics;

[Authorize]
[ApiController]
[Route("api/stats")]
public sealed class StatisticsController : ControllerBase
{
    private readonly RequestStatisticsStore _store;

    public StatisticsController(RequestStatisticsStore store)
    {
        _store = store;
    }

    [HttpGet]
    [EndpointSummary("Request count and average response time per external API.")]
    [ProducesResponseType(typeof(StatisticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public ActionResult<StatisticsResponse> GetStatistics()
    {
        return new StatisticsResponse
        {
            Apis = _store.GetSnapshot(),
        };
    }
}
