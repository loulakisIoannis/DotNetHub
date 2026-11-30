using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Providers.GitHub;

public sealed class GitHubProvider : ISearchProvider
{
    public const string SourceName = "GitHub";

    private const string ApiVersion = "2026-03-10";
    private const string MediaType = "application/vnd.github+json";

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private readonly HttpClient _httpClient;
    private readonly GitHubOptions _options;
    private readonly ILogger<GitHubProvider> _logger;

    public GitHubProvider(HttpClient httpClient, IOptions<GitHubOptions> options, ILogger<GitHubProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
        _httpClient.DefaultRequestHeaders.Accept.ParseAdd(MediaType);
        _httpClient.DefaultRequestHeaders.Add("X-GitHub-Api-Version", ApiVersion);

        if (!string.IsNullOrWhiteSpace(_options.Token))
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _options.Token);
        }
    }

    public string Name => SourceName;

    public async Task<ProviderResult> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var q = Uri.EscapeDataString($"{query} {_options.ScopeQualifier}");
        var url = $"search/repositories?q={q}&per_page={_options.FetchSize}";

        var response = await _httpClient.GetFromJsonAsync<GitHubSearchResponse>(url, JsonOptions, cancellationToken);

        if (response?.Items is null)
        {
            throw new InvalidOperationException("GitHub returned an empty or invalid search response.");
        }

        // GitHub hit its internal search timeout; the partial results are still valid.
        if (response.IncompleteResults)
        {
            _logger.LogWarning("GitHub returned incomplete results for query {Query}.", query);
        }

        var items = response.Items
            .Select((repository, index) => ToSearchItem(repository, rank: index + 1))
            .ToList();
        return new ProviderResult { Items = items };
    }

    private static SearchItem ToSearchItem(GitHubRepository repository, int rank)
    {
        return new SearchItem
        {
            Source = SourceName,
            Rank = rank,
            Title = repository.FullName,
            Description = string.IsNullOrWhiteSpace(repository.Description) ? null : repository.Description,
            Url = repository.HtmlUrl,
            Author = repository.Owner?.Login,
            LastActivityAt = repository.PushedAt,
            Popularity = new Popularity { Metric = "stars", Value = repository.StargazersCount },
            Tags = repository.Topics ?? Array.Empty<string>(),
        };
    }
}
