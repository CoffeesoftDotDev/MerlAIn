using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using MerlAIn.Api;
using MerlAIn.Api.Agent;
using MerlAIn.Api.Answers;
using MerlAIn.Api.Auth;
using MerlAIn.Api.Books;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

if (args is ["--mcp-server", ..])
{
    await SyntheticRulesTools.RunServerAsync();
    return 0;
}

var command = args.FirstOrDefault() is AdminCommands.Setup or AdminCommands.Reset or ReplayCommand.Name ? args[0] : null;
var builder = WebApplication.CreateBuilder(command is null ? args : []);
var configuration = builder.Configuration;
var services = builder.Services;

services.Configure<AuthOptions>(configuration.GetSection("Auth"));
services.Configure<StorageOptions>(configuration.GetSection("Storage"));
services.Configure<ImportOptions>(configuration.GetSection("Import"));
services.Configure<SearchOptions>(configuration.GetSection("Search"));
services.Configure<ModelOptions>(configuration.GetSection("Model"));

services.AddSingleton(TimeProvider.System);
services.AddDbContext<MerlAInDbContext>(o => o.UseNpgsql(configuration.GetConnectionString("MerlAIn")));
services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddProblemDetails();

// Authentication: every endpoint requires a session unless marked anonymous.
services.AddScoped<AccountService>();
services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthenticationHandler.SchemeName, null);
services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(AuthEndpoints.LoginRateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

// Books: storage, extraction and background import.
services.AddSingleton<IBookFileStore, S3BookFileStore>();
var import = configuration.GetSection("Import").Get<ImportOptions>() ?? new ImportOptions();
if (import.Extractor.Equals("text", StringComparison.OrdinalIgnoreCase))
{
    services.AddSingleton<IPageTextExtractor, TextLayerExtractor>();
}
else
{
    services.AddHttpClient<IPageTextExtractor, DoclingExtractor>(client =>
    {
        client.BaseAddress = new Uri(import.DoclingUrl.TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(import.PageTimeoutSeconds);
    });
}

services.AddSingleton<BookImportQueue>();
services.AddScoped<BookImporter>();
services.AddHostedService<BookImportWorker>();

// Search and answers.
services.AddHttpClient(MeilisearchSectionSearch.HttpClientName, (provider, client) =>
{
    var search = provider.GetRequiredService<IOptions<SearchOptions>>().Value;
    client.BaseAddress = new Uri(search.Url.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(30);
    if (!string.IsNullOrEmpty(search.ApiKey))
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", search.ApiKey);
    }
});
services.AddSingleton<ISectionSearch, MeilisearchSectionSearch>();
services.AddSingleton(provider => ModelClientFactory.Create(provider.GetRequiredService<IOptions<ModelOptions>>()));
services.AddSingleton<IAnswerInterpreter, ModelInterpreter>();
services.AddScoped<AnswerService>();

// Agent conversations with the local MCP search tool.
services.AddSingleton<RulesToolGateway>();
services.AddSingleton(provider => RulesAgent.Create(
    provider.GetRequiredService<IChatClient>(),
    provider.GetRequiredService<RulesToolGateway>()));
services.AddScoped<AgentConversations>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<MerlAInDbContext>();
    if (db.Database.IsNpgsql())
    {
        await db.Database.MigrateAsync();
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }
}

if (command is AdminCommands.Setup or AdminCommands.Reset)
{
    return await AdminCommands.RunAsync(command, args, app.Services);
}

if (command == ReplayCommand.Name)
{
    return await ReplayCommand.RunAsync(args, app.Services, Console.Out);
}

var auth = app.Services.GetRequiredService<IOptions<AuthOptions>>().Value;
if (!string.IsNullOrWhiteSpace(auth.TrustedProxies))
{
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
    };
    forwarded.KnownProxies.Clear();
    forwarded.KnownIPNetworks.Clear();
    foreach (var entry in auth.TrustedProxies.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        if (entry.Contains('/'))
        {
            forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(entry));
        }
        else
        {
            forwarded.KnownProxies.Add(IPAddress.Parse(entry));
        }
    }

    app.UseForwardedHeaders(forwarded);
}

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAuthEndpoints();
app.MapBookEndpoints();
app.MapConversationEndpoints();
app.MapGet("/api/status", (IOptions<ModelOptions> model, IOptions<ImportOptions> options) => new
{
    modelConfigured = model.Value.IsConfigured,
    modelName = model.Value.IsConfigured ? model.Value.Name : null,
    ocr = !options.Value.Extractor.Equals("text", StringComparison.OrdinalIgnoreCase),
});
app.Map("/api/{**rest}", () => Results.NotFound());
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

await app.RunAsync();
return 0;

/// <summary>Exposes the entry point to the tests.</summary>
public partial class Program;
