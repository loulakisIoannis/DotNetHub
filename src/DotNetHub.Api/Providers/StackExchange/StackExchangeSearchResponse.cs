namespace DotNetHub.Api.Providers.StackExchange;

internal sealed record StackExchangeSearchResponse
{
    public required IReadOnlyList<StackExchangeQuestion> Items { get; init; }
}

internal sealed record StackExchangeQuestion
{
    public required string Title { get; init; }

    public required string Link { get; init; }

    public StackExchangeOwner? Owner { get; init; }

    public required long LastActivityDate { get; init; }

    public required long Score { get; init; }

    public IReadOnlyList<string>? Tags { get; init; }
}

internal sealed record StackExchangeOwner
{
    public string? DisplayName { get; init; }
}
