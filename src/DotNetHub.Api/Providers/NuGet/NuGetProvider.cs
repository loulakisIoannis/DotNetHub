using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Providers.NuGet;

public sealed class NuGetProvider : ISearchProvider
{
    public const string SourceName = "NuGet";

    private const string IncludePrerelease = "false";

    // Without semVerLevel=2.0.0, NuGet hides packages that use SemVer 2 versions.
    private const string SemVerLevel = "2.0.0";

    private readonly HttpClient _httpClient;
    private readonly NuGetOptions _options;

    public NuGetProvider(HttpClient httpClient, IOptions<NuGetOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public string Name => SourceName;

    public async Task<ProviderResult> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var url = $"{_options.SearchUrl}?q={Uri.EscapeDataString(query)}&take={_options.FetchSize}"
            + $"&prerelease={IncludePrerelease}&semVerLevel={SemVerLevel}";

        var response = await _httpClient.GetFromJsonAsync<NuGetSearchResponse>(url, cancellationToken);

        if (response?.Data is null)
        {
            throw new InvalidOperationException("NuGet returned an empty or invalid search response.");
        }

        var items = response.Data
            .Select((package, index) => ToSearchItem(package, rank: index + 1))
            .ToList();
        return new ProviderResult { Items = items };
    }

    private static SearchItem ToSearchItem(NuGetPackage package, int rank)
    {
        string? author = null;
        if (package.Authors is not null && package.Authors.Count > 0)
        {
            author = string.Join(", ", package.Authors);
        }

        return new SearchItem
        {
            Source = SourceName,
            Rank = rank,
            Title = package.Id,
            Description = string.IsNullOrWhiteSpace(package.Description) ? null : package.Description,
            Url = $"https://www.nuget.org/packages/{Uri.EscapeDataString(package.Id)}",
            Author = author,
            Popularity = new Popularity { Metric = "downloads", Value = package.TotalDownloads },
            Tags = package.Tags ?? Array.Empty<string>(),
        };
    }
}
