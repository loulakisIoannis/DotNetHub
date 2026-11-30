# DotNetHub

An ASP.NET Core (.NET 10) API that searches three developer sources at once for a .NET topic (e.g. `redis`) and returns one merged list that can be filtered, sorted and paged.

| Source | Returns | Popularity metric |
|---|---|---|
| NuGet | Packages | downloads |
| GitHub | C# repositories | stars |
| Stack Overflow | Questions tagged `c#` | votes |

## Quick start

Prerequisite: the .NET 10 SDK.

```bash
dotnet run --project src/DotNetHub.Api
```

- Swagger UI: http://localhost:5079/swagger (Development only; OpenAPI document at `/openapi/v1.json`)
- Tests: `dotnet test`
- Manual requests: `http/dotnethub-api.http` (Visual Studio, Rider or VS Code REST Client)

Both endpoints need a JWT bearer token. For local use, create one with:

```bash
dotnet user-jwts create --project src/DotNetHub.Api --output token
```

Paste it into **Authorize** in Swagger UI (without the `Bearer ` prefix) or into `@token` in the `.http` file.

The external APIs need no keys. Two optional keys raise their rate limits:

| Key | Without | With |
|---|---|---|
| `GitHub:Token` | 10 searches/min | 30 searches/min |
| `StackExchange:Key` | 300 requests/day | 10,000 requests/day |

To set them:

```bash
dotnet user-secrets set "GitHub:Token" "<token>" --project src/DotNetHub.Api
dotnet user-secrets set "StackExchange:Key" "<key>" --project src/DotNetHub.Api
```

## API

### `GET /api/search`

| Parameter | Default | Description |
|---|---|---|
| `query` | (required) | Search text, 1–100 characters. |
| `sources` | all | Repeat the key to pick sources: `sources=nuget&sources=github`. Case-insensitive. Valid: `NuGet`, `GitHub`, `StackOverflow`. Unselected sources are not called. |
| `since` | – | Date (`2025-01-01`), read as midnight UTC. Keeps items whose `lastActivityAt` is on or after it; undated items are dropped. |
| `sort` | `relevance` | `relevance`: each source's own ranking, interleaved. `popularity`: each source sorted by its own metric, then interleaved (downloads, stars and votes are not comparable). `newest`: by `lastActivityAt`, undated items last. |
| `page` | `1` | 1–1000. |
| `pageSize` | `20` | 1–50. |

Example (`GET /api/search?query=redis&pageSize=2`, GitHub unavailable, illustrative values):

```json
{
  "page": 1,
  "pageSize": 2,
  "totalCount": 40,
  "sources": [
    { "name": "NuGet", "status": "Success", "itemCount": 20 },
    { "name": "GitHub", "status": "Failed", "itemCount": 0 },
    { "name": "StackOverflow", "status": "Success", "itemCount": 20 }
  ],
  "items": [
    {
      "source": "NuGet",
      "rank": 1,
      "title": "StackExchange.Redis",
      "description": "High performance Redis client...",
      "url": "https://www.nuget.org/packages/StackExchange.Redis",
      "author": "Stack Exchange Inc.",
      "lastActivityAt": null,
      "popularity": { "metric": "downloads", "value": 512000000 },
      "tags": ["Async", "Redis", "Cache"]
    },
    {
      "source": "StackOverflow",
      "rank": 1,
      "title": "How to use Redis cache in ASP.NET Core?",
      "description": null,
      "url": "https://stackoverflow.com/questions/...",
      "author": "...",
      "lastActivityAt": "2025-03-14T09:21:07+00:00",
      "popularity": { "metric": "votes", "value": 42 },
      "tags": ["c#", "asp.net-core", "redis"]
    }
  ]
}
```

- A failing source does not fail the request; the other results are returned with `200`. Its `status` is `Stale` (last good results for that query, up to 12 h old) or `Failed` (no saved results).
- `itemCount` is what each source returned; `totalCount` is what is left after `since`, before paging.

### `GET /api/stats`

Request statistics per external API since the app started:

```json
{
  "apis": [
    {
      "name": "GitHub",
      "totalRequests": 3,
      "averageResponseTimeMs": 1028.6,
      "buckets": [
        { "name": "Fast", "requestCount": 0, "averageResponseTimeMs": null },
        { "name": "Average", "requestCount": 1, "averageResponseTimeMs": 812.4 },
        { "name": "Slow", "requestCount": 2, "averageResponseTimeMs": 1136.7 }
      ]
    }
  ]
}
```

- One request = one real HTTP call to the external API. Retries count separately; cache hits and calls blocked by the circuit breaker are not counted. Failed and timed-out calls are counted.
- Buckets: `Fast` < 300 ms, `Average` 300–1000 ms, `Slow` > 1000 ms (configurable). The assignment's 100/200 ms example would put almost every call over the internet into `Slow`.
- An API appears after its first outgoing call; an empty bucket has `averageResponseTimeMs: null`.

### Errors

No or invalid token returns `401`. Invalid input returns `400` with `ValidationProblemDetails` (an unknown source lists the valid ones). Unexpected errors return `500` with `ProblemDetails` and a `traceId`; details are only in the logs.

## Configuration

All in `src/DotNetHub.Api/appsettings.json`. Settings are validated at startup, except `Resilience`, which is checked on the first request.

| Section | Controls | Value |
|---|---|---|
| `NuGet`, `GitHub`, `StackExchange` | Endpoints, results fetched per source (`FetchSize`), .NET scope (`language:C#`, tag `c#`) | 20 per source |
| `Cache` | Fresh results (`Expiration`), last good results for failures (`StaleExpiration`) | 5 min / 12 h |
| `Resilience` | Timeouts, retries and circuit breaker per source | 3 s per attempt, 8 s total, 2 retries |
| `Statistics` | Bucket thresholds (`FastThreshold`, `SlowThreshold`) | 300 ms / 1 s |
| `AnomalyDetection` | Check interval, window, threshold, minimum requests | 1 min / 5 min / 50% / 5 |
| `Authentication:Schemes:Bearer` | JWT issuer and audiences (`appsettings.Development.json`, written by `dotnet user-jwts`) | – |

## How it works

`SearchController` → `SearchAggregator` → per source: cache → provider → `HttpClient` (resilience → statistics) → external API.

| Requirement | How | Where |
|---|---|---|
| Several APIs in parallel | Selected sources run concurrently (`Task.WhenAll`). | `Aggregation/SearchAggregator.cs` |
| Easy integration of new APIs | See *Adding a source* below. | `Providers/SearchProviderRegistration.cs` |
| Filter and sort | Applied locally to the merged results. | `Aggregation/ResultMerger.cs` |
| Error handling and fallback | A failing source is isolated and falls back to its last good results (`Stale`) or is marked `Failed`. | `Aggregation/`, `Caching/` |
| Transient failures | Timeouts, retries and a circuit breaker per source; rate limits (429, 403) are not retried. | `Providers/SearchProviderResilience.cs` |
| Caching | `HybridCache` per source and query; one upstream call for concurrent identical requests. | `Caching/` |
| Request statistics | A `DelegatingHandler` times every outgoing call into a thread-safe in-memory store. | `Statistics/` |
| Anomaly detection (optional) | A `BackgroundService` logs when an API's last-5-min average is over 50% slower than before. | `AnomalyDetection/` |
| JWT authentication (optional) | `[Authorize]` on both endpoints; tokens from `dotnet user-jwts` locally. | `Program.cs`, `Authentication/` |
| Tests | Unit tests per component (providers with a fake `HttpMessageHandler`, a concurrency test for statistics); integration tests for authentication and validation. | `tests/` |

Adding a source: implement `ISearchProvider` with an options class, add its config section, and register it in `Program.cs`. It gets caching, resilience and statistics automatically and becomes a valid `sources` value.

```csharp
builder.Services.AddSearchProvider<MyProvider, MyOptions>(MyOptions.SectionName, MyProvider.SourceName);
```

## Known limitations

### By design

- Filtering and sorting apply to the top 20 results per source (`FetchSize`), not to the whole site, so there are at most 60 items. For example, `since` on Stack Overflow often keeps few items, because the most relevant questions are old.
- NuGet search returns no dates: NuGet items are dropped when `since` is set and come last with `sort=newest`.

### Not handled yet

- The NuGet search URL is configured, not discovered from the service index as the NuGet docs recommend. This saves a startup call.
- Stack Exchange throttling comes back as HTTP 400, so it is not treated as a rate limit, and its `backoff` field (seconds to wait) is not honoured.
- Last good results are kept for 12 h and the cache has no size limit, so memory grows with the number of distinct successful queries.
