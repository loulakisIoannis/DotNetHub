namespace DotNetHub.Api.Providers.GitHub;

internal sealed record GitHubSearchResponse
{
    public required bool IncompleteResults { get; init; }

    public required IReadOnlyList<GitHubRepository> Items { get; init; }
}

internal sealed record GitHubRepository
{
    public required string FullName { get; init; }

    public string? Description { get; init; }

    public required string HtmlUrl { get; init; }

    public GitHubOwner? Owner { get; init; }

    public DateTimeOffset? PushedAt { get; init; }

    public required long StargazersCount { get; init; }

    public IReadOnlyList<string>? Topics { get; init; }
}

internal sealed record GitHubOwner
{
    public required string Login { get; init; }
}
