using System.Net;
using System.Net.Http.Headers;
using System.Threading.RateLimiting;
using MerlAIn.Api;
using MerlAIn.Api.Agent;
using MerlAIn.Api.Answers;
using MerlAIn.Api.Auth;
using MerlAIn.Api.Books;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using MerlAIn.Api.Telemetry;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using OpenTelemetry.Logs;

var command = args.FirstOrDefault() is AdminCommands.Setup or AdminCommands.Reset or ReplayCommand.Name or ImportWorkerCommand.Name or SearchServiceCommand.Name
    ? args[0]
    : null;
var importWorker = command == ImportWorkerCommand.Name;
var searchService = command == SearchServiceCommand.Name;
var builder = WebApplication.CreateBuilder(command is null ? args : []);
var configuration = builder.Configuration;
var services = builder.Services;
// Captured tool arguments and results only go to OTLP: the console is persisted, conversations are not.
builder.Logging.AddFilter<ConsoleLoggerProvider>(RulesAgent.ToolContentLogCategory, LogLevel.None);
// Routine HTTP client and database command logs would bury the tool calls in the exported logs.
builder.Logging.AddFilter<OpenTelemetryLoggerProvider>("System.Net.Http.HttpClient", LogLevel.Warning);
builder.Logging.AddFilter<OpenTelemetryLoggerProvider>("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
// Standard GenAI switch: messages, tool arguments and results are only exported when it is "true".
bool CaptureContent() =>
    bool.TryParse(configuration["OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT"], out var capture) && capture;

if (!string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    // Traces and metrics: one OpenTelemetry resource per logical service (MerlAIn.Api, MerlAIn.Agent.Chat, ...).
    // Logs come from the host's loggers, which have a single resource: the API's, the worker's replica or the search service's.
    var (telemetryHost, logService) = command switch
    {
        ImportWorkerCommand.Name => (TelemetryHost.ImportWorker, TelemetryServices.ImportWorker),
        SearchServiceCommand.Name => (TelemetryHost.SearchService, TelemetryServices.ApiSearch),
        _ => (TelemetryHost.Api, TelemetryServices.Api),
    };
    services.AddHostedService(provider => new TelemetryExport(provider.GetRequiredService<IConfiguration>(), telemetryHost));
    var logInstance = importWorker ? configuration["Import:WorkerInstance"] : null;
    services.AddOpenTelemetry()
        .ConfigureResource(resource => resource.AddMerlAInService(logService, logInstance))
        .WithLogging(
            logging =>
            {
                if (!CaptureContent())
                {
                    logging.AddProcessor(new AgentLogProcessor());
                }

                logging.AddOtlpExporter();
            },
            options => options.IncludeFormattedMessage = true);
}

services.Configure<AuthOptions>(configuration.GetSection("Auth"));
services.Configure<StorageOptions>(configuration.GetSection("Storage"));
services.Configure<SearchOptions>(configuration.GetSection("Search"));
services.AddOptions<ModelOptions>()
    .Bind(configuration.GetSection("Model"))
    .Validate(o => o.TurnTimeoutSeconds > 0, "Model__TurnTimeoutSeconds must be positive.")
    .ValidateOnStart();

services.AddSingleton(TimeProvider.System);
services.AddDbContext<MerlAInDbContext>(o => o.UseNpgsql(configuration.GetConnectionString("MerlAIn")));
services.ConfigureHttpJsonOptions(o => ApiJson.Configure(o.SerializerOptions));
services.AddProblemDetails();
// A body that cannot be bound answers 400 (not an exception) in every environment.
services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
services.AddOpenApi("v1", o =>
{
    o.AddDocumentTransformer(OpenApiMetadata.DescribeDocumentAsync);
    o.AddOperationTransformer(OpenApiMetadata.RequireSessionAsync);
    o.AddSchemaTransformer(SearchEndpoints.DescribeRequestAsync);
});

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
#pragma warning disable CA1416 // PDFium ships for Windows, Linux and macOS.
services.AddSingleton<IOcrEngine, TesseractOcrEngine>();
#pragma warning restore CA1416
services.AddSingleton<IPageTextExtractor, PdfPageExtractor>();

// The search service never imports: the consumer and the sweeper would start and need the database.
if (!searchService)
{
    services.AddBookImport(configuration, importWorker ? ImportRole.Worker : ImportRole.Api);
}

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
services.AddSingleton<MeilisearchSectionSearch>();
services.AddSingleton<ISectionSearch>(provider => new TracedSectionSearch(provider.GetRequiredService<MeilisearchSectionSearch>()));
services.AddSingleton(provider => ModelClientFactory.Create(provider.GetRequiredService<IOptions<ModelOptions>>()));
services.AddScoped<BookSearch>();
services.AddScoped<AnswerService>();
services.AddSingleton<ConversationStore>();

// The rules agent and its local MCP search tool.
services.AddSingleton<RulesToolGateway>();
services.AddSingleton(provider => RulesAgent.Create(
    provider.GetRequiredService<IChatClient>(),
    provider.GetRequiredService<RulesToolGateway>(),
    provider.GetRequiredService<ILoggerFactory>(),
    CaptureContent()));

var app = builder.Build();

// The worker serves only its health: it never migrates (the API owns the schema), nor maps a route.
if (importWorker)
{
    return await ImportWorkerCommand.RunAsync(app);
}

// The search service serves only the search port, and touches no database either.
if (searchService)
{
    return await SearchServiceCommand.RunAsync(app);
}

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
// Errors without a body (401, 404, 429…) are returned as application/problem+json.
app.UseStatusCodePages();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Every feature is served under /api/v1 (ADR 0005).
var api = app.MapGroup("/api/v1");
api.ProducesProblem(StatusCodes.Status401Unauthorized);
api.MapAuthEndpoints();
api.MapBookEndpoints();
api.MapConversationEndpoints();
api.MapSearchEndpoints();
api.MapGet("/status", (IOptions<ModelOptions> model, IOcrEngine ocr) =>
        new StatusResponse(model.Value.IsConfigured, model.Value.IsConfigured ? model.Value.Name : null, ocr.IsAvailable))
    .WithName("getStatus").WithSummary("Says which optional capabilities are configured.").WithTags(ApiTags.Status);
app.Map("/api/{**rest}", () => Results.NotFound()).ExcludeFromDescription();
app.MapGet("/health", () => new HealthResponse("ok")).AllowAnonymous()
    .WithName("getHealth").WithSummary("Liveness probe.").WithTags(ApiTags.Status);
// Served to signed-in clients only, like every other endpoint.
app.MapOpenApi();
app.MapFallbackToFile("index.html").AllowAnonymous().ExcludeFromDescription();

await app.RunAsync();
return 0;

/// <summary>Exposes the entry point to the tests.</summary>
public partial class Program;
