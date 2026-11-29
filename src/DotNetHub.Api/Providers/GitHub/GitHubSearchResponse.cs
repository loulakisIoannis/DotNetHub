namespace DotNetHub.Api.Providers.GitHub;

internal sealed record GitHubSearchResponse(bool IncompleteResults, IReadOnlyList<GitHubRepository> Items);

internal sealed record GitHubRepository(
    string FullName,
    string? Description,
    string HtmlUrl,
    GitHubOwner? Owner,
    DateTimeOffset? PushedAt,
    long StargazersCount,
    IReadOnlyList<string>? Topics);

internal sealed record GitHubOwner(string Login);
