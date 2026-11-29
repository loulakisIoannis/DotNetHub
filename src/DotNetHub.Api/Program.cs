using DotNetHub.Api.Providers;
using DotNetHub.Api.Providers.GitHub;
using DotNetHub.Api.Providers.NuGet;
using DotNetHub.Api.Providers.StackExchange;

var builder = WebApplication.CreateBuilder(args);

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
    http.ConfigureHttpClient(client => client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent)));

builder.Services.AddHttpClient<NuGetProvider>();
builder.Services.AddTransient<ISearchProvider>(sp => sp.GetRequiredService<NuGetProvider>());

builder.Services.AddHttpClient<GitHubProvider>();
builder.Services.AddTransient<ISearchProvider>(sp => sp.GetRequiredService<GitHubProvider>());

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.Run();
