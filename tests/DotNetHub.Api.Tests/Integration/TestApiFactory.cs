using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace DotNetHub.Api.Tests.Integration;

// Runs the real app in memory. Token validation is switched to a key owned by the test,
// so the tests do not depend on dotnet user-jwts or user secrets on the machine.
public sealed class TestApiFactory : WebApplicationFactory<Program>
{
    private const string Issuer = "dotnethub-tests";
    private const string Audience = "dotnethub-api";

    private readonly SymmetricSecurityKey _signingKey = CreateKey();

    public string CreateToken()
    {
        return CreateToken(_signingKey);
    }

    public string CreateTokenSignedWithAnotherKey()
    {
        return CreateToken(CreateKey());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = Issuer,
                    ValidAudience = Audience,
                    IssuerSigningKey = _signingKey,
                };
            });
        });
    }

    private static string CreateToken(SymmetricSecurityKey key)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };
        var handler = new JsonWebTokenHandler();
        return handler.CreateToken(descriptor);
    }

    private static SymmetricSecurityKey CreateKey()
    {
        return new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
    }
}
