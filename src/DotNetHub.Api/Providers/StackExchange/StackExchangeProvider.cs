using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Providers.StackExchange;

public sealed class StackExchangeProvider : ISearchProvider
{
    public const string SourceName = "StackOverflow";

    private const string ApiVersion = "2.3";

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private readonly HttpClient _httpClient;
    private readonly StackExchangeOptions _options;

    public StackExchangeProvider(HttpClient httpClient, IOptions<StackExchangeOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public string Name => SourceName;

    public async Task<ProviderResult> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var url = $"{ApiVersion}/search/advanced?q={Uri.EscapeDataString(query)}"
            + $"&tagged={Uri.EscapeDataString(_options.Tag)}&site={Uri.EscapeDataString(_options.Site)}"
            + $"&sort=relevance&order=desc&pagesize={_options.FetchSize}";

        if (!string.IsNullOrWhiteSpace(_options.Key))
        {
            url += $"&key={Uri.EscapeDataString(_options.Key)}";
        }

        var response = await _httpClient.GetFromJsonAsync<StackExchangeSearchResponse>(url, JsonOptions, cancellationToken);

        if (response?.Items is null)
        {
            throw new InvalidOperationException("Stack Exchange returned an empty or invalid search response.");
        }

        var items = response.Items
            .Select((question, index) => ToSearchItem(question, rank: index + 1))
            .ToList();
        return new ProviderResult { Items = items };
    }

    // Stack Exchange HTML-encodes text fields (e.g. &#39;), so decode them; dates are Unix seconds.
    private static SearchItem ToSearchItem(StackExchangeQuestion question, int rank)
    {
        return new SearchItem
        {
            Source = SourceName,
            Rank = rank,
            Title = WebUtility.HtmlDecode(question.Title),
            Url = question.Link,
            Author = WebUtility.HtmlDecode(question.Owner?.DisplayName),
            LastActivityAt = DateTimeOffset.FromUnixTimeSeconds(question.LastActivityDate),
            Popularity = new Popularity { Metric = "votes", Value = question.Score },
            Tags = question.Tags ?? Array.Empty<string>(),
        };
    }
}
