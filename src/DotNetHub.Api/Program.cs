using DotNetHub.Api.Aggregation;
using DotNetHub.Api.Providers;
using DotNetHub.Api.Providers.GitHub;
using DotNetHub.Api.Providers.NuGet;
using DotNetHub.Api.Providers.StackExchange;
using System.Net;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

const string UserAgent = "DotNetHub/1.0";

builder.Services.ConfigureHttpClientDefaults(http =>
{
    http.ConfigureHttpClient(client => client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent));
    http.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
    });
});

builder.Services.AddHybridCache();
builder.Services.AddOptions<SearchCacheOptions>()
    .BindConfiguration(SearchCacheOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSearchProvider<NuGetProvider, NuGetOptions>(NuGetOptions.SectionName);
builder.Services.AddSearchProvider<GitHubProvider, GitHubOptions>(GitHubOptions.SectionName);
builder.Services.AddSearchProvider<StackExchangeProvider, StackExchangeOptions>(StackExchangeOptions.SectionName);

builder.Services.AddScoped<SearchAggregator>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "DotNetHub v1"));
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();
