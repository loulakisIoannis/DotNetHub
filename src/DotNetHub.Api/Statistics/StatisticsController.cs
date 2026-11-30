using Microsoft.AspNetCore.Mvc;

namespace DotNetHub.Api.Statistics;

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
    [ProducesResponseType(typeof(StatisticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public ActionResult<StatisticsResponse> GetStatistics()
    {
        return new StatisticsResponse
        {
            Apis = _store.GetSnapshot(),
        };
    }
}
