using Microsoft.Extensions.Options;

namespace DotNetHub.Api.Providers.NuGet;

public sealed class NuGetProvider(HttpClient httpClient, IOptions<NuGetOptions> options) : ISearchProvider
{
    public const string SourceName = "NuGet";

    private const string IncludePrerelease = "false";

    // Without semVerLevel=2.0.0, NuGet hides packages that use SemVer 2 versions.
    private const string SemVerLevel = "2.0.0";

    private readonly NuGetOptions _options = options.Value;

    public string Name => SourceName;

    public async Task<IReadOnlyList<SearchItem>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var url = $"{_options.SearchUrl}?q={Uri.EscapeDataString(query)}&take={_options.FetchSize}"
            + $"&prerelease={IncludePrerelease}&semVerLevel={SemVerLevel}";

        var response = await httpClient.GetFromJsonAsync<NuGetSearchResponse>(url, cancellationToken);

        if (response?.Data is null)
        {
            throw new InvalidOperationException("NuGet returned an empty or invalid search response.");
        }

        return response.Data
            .Select((package, index) => ToSearchItem(package, rank: index + 1))
            .ToList();
    }

    private static SearchItem ToSearchItem(NuGetPackage package, int rank) => new()
    {
        Source = SourceName,
        Rank = rank,
        Title = package.Id,
        Description = string.IsNullOrWhiteSpace(package.Description) ? null : package.Description,
        Url = $"https://www.nuget.org/packages/{Uri.EscapeDataString(package.Id)}",
        Author = package.Authors is { Count: > 0 } authors ? string.Join(", ", authors) : null,
        Popularity = new Popularity("downloads", package.TotalDownloads),
        Tags = package.Tags ?? [],
    };
}
