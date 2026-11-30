using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace DotNetHub.Api.Tests.Integration;

// None of these requests reach an external API: they are rejected, validated
// or answered from memory before any search provider is called.
public class AuthenticationTests : IClassFixture<TestApiFactory>
{
    private readonly TestApiFactory _factory;

    public AuthenticationTests(TestApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/api/search?query=redis")]
    [InlineData("/api/stats")]
    public async Task Get_WithoutToken_Returns401(string url)
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync(url);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetStats_WithValidToken_Returns200()
    {
        // Arrange
        var client = CreateClientWithToken(_factory.CreateToken());

        // Act
        var response = await client.GetAsync("/api/stats");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetStats_WithTokenSignedByAnotherKey_Returns401()
    {
        // Arrange
        var client = CreateClientWithToken(_factory.CreateTokenSignedWithAnotherKey());

        // Act
        var response = await client.GetAsync("/api/stats");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Search_WithValidTokenAndEmptyQuery_Returns400WithCamelCaseError()
    {
        // Arrange
        var client = CreateClientWithToken(_factory.CreateToken());

        // Act
        var response = await client.GetAsync("/api/search?query=");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using (var json = JsonDocument.Parse(body))
        {
            var errors = json.RootElement.GetProperty("errors");
            Assert.True(errors.TryGetProperty("query", out _));
        }
    }

    [Fact]
    public async Task OpenApiDocument_WithoutToken_IsPublicAndDescribesBearerScheme()
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync("/openapi/v1.json");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using (var json = JsonDocument.Parse(body))
        {
            var scheme = json.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
            Assert.Equal("http", scheme.GetProperty("type").GetString());
            Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        }
    }

    private HttpClient CreateClientWithToken(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
