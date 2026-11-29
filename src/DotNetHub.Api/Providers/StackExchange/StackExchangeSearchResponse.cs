namespace DotNetHub.Api.Providers.StackExchange;

internal sealed record StackExchangeSearchResponse(IReadOnlyList<StackExchangeQuestion> Items);

internal sealed record StackExchangeQuestion(
    string Title,
    string Link,
    StackExchangeOwner? Owner,
    long LastActivityDate,
    long Score,
    IReadOnlyList<string>? Tags);

internal sealed record StackExchangeOwner(string? DisplayName);
