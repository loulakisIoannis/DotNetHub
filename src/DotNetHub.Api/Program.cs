using System.Net;
using System.Text.Json.Serialization;
using DotNetHub.Api.Aggregation;
using DotNetHub.Api.Providers;
using DotNetHub.Api.Providers.GitHub;
using DotNetHub.Api.Providers.NuGet;
using DotNetHub.Api.Providers.StackExchange;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

builder.Services.AddOptions<NuGetOptions>()
    .BindConfiguration(NuGetOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<GitHubOptions>()
    .BindConfiguration(GitHubOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<StackExchangeOptions>()
    .BindConfiguration(StackExchangeOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

const string UserAgent = "DotNetHub/1.0";

builder.Services.ConfigureHttpClientDefaults(http =>
{
    http.ConfigureHttpClient(client => client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent));
    http.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
    });
});

builder.Services.AddHttpClient<NuGetProvider>();
builder.Services.AddTransient<ISearchProvider>(serviceProvider => serviceProvider.GetRequiredService<NuGetProvider>());

builder.Services.AddHttpClient<GitHubProvider>();
builder.Services.AddTransient<ISearchProvider>(serviceProvider => serviceProvider.GetRequiredService<GitHubProvider>());

builder.Services.AddHttpClient<StackExchangeProvider>();
builder.Services.AddTransient<ISearchProvider>(serviceProvider => serviceProvider.GetRequiredService<StackExchangeProvider>());

builder.Services.AddScoped<SearchAggregator>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();
