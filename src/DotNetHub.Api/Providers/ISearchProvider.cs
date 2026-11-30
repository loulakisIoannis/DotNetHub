namespace DotNetHub.Api.Providers;

public interface ISearchProvider
{
    string Name { get; }

    // Throw on failure; an empty list means the source answered with no results.
    Task<ProviderResult> SearchAsync(string query, CancellationToken cancellationToken);
}
