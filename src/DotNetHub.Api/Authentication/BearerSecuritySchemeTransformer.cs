using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace DotNetHub.Api.Authentication;

// Tells the OpenAPI document that the API expects a bearer token,
// so Swagger UI shows an Authorize button and sends the token on "Try it out".
public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    private const string SchemeName = "Bearer";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var scheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
        };

        if (document.Components is null)
        {
            document.Components = new OpenApiComponents();
        }

        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            { SchemeName, scheme },
        };

        var requirement = new OpenApiSecurityRequirement
        {
            { new OpenApiSecuritySchemeReference(SchemeName, document), new List<string>() },
        };
        document.Security = new List<OpenApiSecurityRequirement> { requirement };

        return Task.CompletedTask;
    }
}
