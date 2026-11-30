using DotNetHub.Api.Aggregation;
using DotNetHub.Api.AnomalyDetection;
using DotNetHub.Api.Authentication;
using DotNetHub.Api.Caching;
using DotNetHub.Api.Providers;
using DotNetHub.Api.Providers.GitHub;
using DotNetHub.Api.Providers.NuGet;
using DotNetHub.Api.Providers.StackExchange;
using DotNetHub.Api.Statistics;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Net;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddProblemDetails();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddAuthorization();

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

builder.Services.AddSingleton<RequestStatisticsStore>();
builder.Services.AddOptions<StatisticsOptions>()
    .BindConfiguration(StatisticsOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(options => options.FastThreshold < options.SlowThreshold, "Statistics:FastThreshold must be lower than Statistics:SlowThreshold.")
    .ValidateOnStart();

builder.Services.AddSingleton<PerformanceAnomalyDetector>();
builder.Services.AddHostedService<AnomalyDetectionService>();
builder.Services.AddOptions<AnomalyDetectionOptions>()
    .BindConfiguration(AnomalyDetectionOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(options => options.IsWindowWholeMultipleOfInterval(), "AnomalyDetection:Window must be a whole multiple of AnomalyDetection:Interval.")
    .ValidateOnStart();

builder.Services.AddSearchProvider<NuGetProvider, NuGetOptions>(NuGetOptions.SectionName, NuGetProvider.SourceName);
builder.Services.AddSearchProvider<GitHubProvider, GitHubOptions>(GitHubOptions.SectionName, GitHubProvider.SourceName);
builder.Services.AddSearchProvider<StackExchangeProvider, StackExchangeOptions>(StackExchangeOptions.SectionName, StackExchangeProvider.SourceName);

builder.Services.AddScoped<SearchAggregator>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "DotNetHub v1"));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
