using MerlAIn.Api.Search;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MerlAIn.Api.Tests;

/// <summary>
/// A search port that keeps what it is given, for the tests of the search service and of its client. Unlike
/// <see cref="FakeSearch"/> it honours the cancellation token, fails on any operation when told to, answers with a notice
/// when told to and records the whole of every query.
/// </summary>
internal sealed class RecordingSearch : ISectionSearch
{
    private readonly Dictionary<string, SearchSection> _indexed = [];

    /// <summary>The passages the port holds.</summary>
    public IReadOnlyList<SearchSection> Indexed => [.. _indexed.Values];

    public List<SearchQueryRequest> Queries { get; } = [];

    /// <summary>The score of every hit.</summary>
    public double Score { get; } = 0.8125;

    /// <summary>When set, every query answers with it, as a fall back to keywords does.</summary>
    public string? Notice { get; set; }

    /// <summary>When set, every operation fails with this message, as when the engine is down.</summary>
    public string? FailWith { get; set; }

    public Task IndexAsync(IReadOnlyList<SearchSection> sections, CancellationToken ct = default)
    {
        Begin(ct);
        foreach (var section in sections)
        {
            _indexed[section.Id] = section;
        }

        return Task.CompletedTask;
    }

    public Task ReplaceBookAsync(Guid bookId, IReadOnlyList<SearchSection> sections, CancellationToken ct = default)
    {
        Begin(ct);
        foreach (var id in _indexed.Where(p => p.Value.BookId == bookId).Select(p => p.Key).ToList())
        {
            _indexed.Remove(id);
        }

        foreach (var section in sections)
        {
            _indexed[section.Id] = section;
        }

        return Task.CompletedTask;
    }

    public Task<SearchResults> SearchAsync(string query, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default)
    {
        Begin(ct);
        Queries.Add(new SearchQueryRequest(query, mode, limit, semanticRatio));
        var hits = _indexed.Values
            .Where(s => s.Text.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Take(limit)
            .Select(s => new SearchHit(s, Score))
            .ToList();
        return Task.FromResult(Notice is null ? new SearchResults(hits, mode) : new SearchResults(hits, SearchMode.Keyword, Notice));
    }

    private void Begin(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (FailWith is not null)
        {
            throw new SearchUnavailableException(FailWith);
        }
    }
}

/// <summary>
/// The search service as <c>Program.cs</c> builds it (the JSON settings, the problem documents, a session required
/// unless a route says otherwise) on a test server, over any search port.
/// </summary>
internal static class SearchServiceHost
{
    /// <param name="search">The port the service serves.</param>
    /// <param name="describe">Also serves the generated OpenAPI document, at <c>/openapi/search-v1.json</c>.</param>
    public static async Task<WebApplication> StartAsync(ISectionSearch search, bool describe = false)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var services = builder.Services;
        services.AddSingleton(search);
        services.ConfigureHttpJsonOptions(o => ApiJson.Configure(o.SerializerOptions));
        services.AddProblemDetails();
        services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
        services.AddAuthentication().AddCookie();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        if (describe)
        {
            services.AddOpenApi("search-v1", o => o.AddDocumentTransformer(SearchServiceContract.DescribeDocumentAsync));
        }

        var app = builder.Build();
        SearchServiceCommand.Map(app);
        if (describe)
        {
            app.MapOpenApi().AllowAnonymous();
        }

        await app.StartAsync();
        return app;
    }
}

/// <summary>
/// The two sidecars between a caller and the search service, as far as the contract goes: a call to
/// <c>v1.0/invoke/{app id}/method/{path}</c> reaches <c>{path}</c> on the service, with its method, body and headers.
/// The real sidecars are not simulated here: the same operations are compared through them on a running stack.
/// </summary>
internal sealed class SimulatedSidecar(string appId, HttpClient service) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var prefix = $"/v1.0/invoke/{appId}/method";
        var path = request.RequestUri!.AbsolutePath;
        Assert.StartsWith(prefix + "/", path);
        var forwarded = new HttpRequestMessage(request.Method, path[prefix.Length..] + request.RequestUri.Query)
        {
            Content = request.Content,
        };
        foreach (var header in request.Headers)
        {
            forwarded.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return await service.SendAsync(forwarded, cancellationToken);
    }
}

/// <summary>The search port of a process that reaches the search service through its sidecar, registered as <c>Program.cs</c> registers it.</summary>
internal static class DaprSearchClient
{
    public const string SidecarAddress = "http://sidecar.test:3500";

    /// <param name="sidecar">What answers at the address of the sidecar.</param>
    /// <param name="settings">Settings that replace the defaults of the test: the Dapr transport and <see cref="SidecarAddress"/>.</param>
    public static ServiceProvider Build(HttpMessageHandler sidecar, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Search:Transport"] = "Dapr",
                ["Dapr:HttpEndpoint"] = SidecarAddress,
            })
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
            .Build();
        var services = new ServiceCollection().AddLogging();
        services.AddSectionSearch(configuration, SearchRole.Client);
        services.AddHttpClient(DaprSectionSearch.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => sidecar);
        return services.BuildServiceProvider();
    }
}
