using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using MerlAIn.Api.Search;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

/// <summary>The Dapr client of the search port: what it sends to its sidecar, how it reads the answer and when it gives up.</summary>
public class DaprSectionSearchTests
{
    private static readonly Guid Book = Guid.Parse("3f2b8c1e-5d4a-4e7b-9c0d-1a2b3c4d5e6f");

    private static readonly SearchSection Passage = new("a", Book, 3, "Épée", "Texte de l'épée.") { H1 = "Un", H2 = "Deux", H3 = "Trois" };

    [Theory]
    [InlineData("http://sidecar.test:3500")]
    [InlineData("http://sidecar.test:3500/")]
    public async Task Each_operation_is_one_invocation_of_the_search_service_through_the_sidecar_of_the_process(string endpoint)
    {
        var sidecar = new ScriptedSidecar((request, _) => Task.FromResult(Answer(request)));
        using var provider = DaprSearchClient.Build(sidecar, ("Dapr:HttpEndpoint", endpoint), ("Search:ServiceAppId", "search-test"));
        var port = provider.GetRequiredService<ISectionSearch>();

        var results = await port.SearchAsync("attaque", SearchMode.Hybrid, 7, 0.35);
        await port.IndexAsync([Passage]);
        await port.ReplaceBookAsync(Book, []);

        Assert.Equal(SearchMode.Hybrid, results.Mode);
        Assert.Equal(
        [
            "POST http://sidecar.test:3500/v1.0/invoke/search-test/method/internal/search/v1/queries",
            "POST http://sidecar.test:3500/v1.0/invoke/search-test/method/internal/search/v1/sections",
            "PUT http://sidecar.test:3500/v1.0/invoke/search-test/method/internal/search/v1/books/3f2b8c1e-5d4a-4e7b-9c0d-1a2b3c4d5e6f/sections",
        ], sidecar.Calls.Select(call => $"{call.Method} {call.Uri}"));
        Assert.Equal("""{"query":"attaque","mode":"Hybrid","limit":7,"semanticRatio":0.35}""", sidecar.Calls[0].Body);
        Assert.Equal("""{"sections":[]}""", sidecar.Calls[2].Body);
    }

    [Fact]
    public async Task The_bodies_are_written_as_the_host_writes_its_own_json()
    {
        using var factory = new ApiFactory();
        var host = factory.Services.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        var sidecar = new ScriptedSidecar((request, _) => Task.FromResult(Answer(request)));
        using var provider = DaprSearchClient.Build(sidecar);
        var port = provider.GetRequiredService<ISectionSearch>();

        await port.SearchAsync("attaque", SearchMode.Semantic, 7);
        await port.IndexAsync([Passage]);

        Assert.Equal(JsonSerializer.Serialize(new SearchQueryRequest("attaque", SearchMode.Semantic, 7), host), sidecar.Calls[0].Body);
        Assert.Equal(JsonSerializer.Serialize(new SearchSectionsRequest([Passage]), host), sidecar.Calls[1].Body);
    }

    [Theory]
    [InlineData(503, """{"title":"Service Unavailable","status":503,"detail":"La recherche est indisponible (500)."}""", "La recherche est indisponible (500).")]
    [InlineData(503, "", "La recherche a refusé la requête (503).")]
    [InlineData(500, """{"errorCode":"ERR_DIRECT_INVOKE","message":"fail to invoke, id: merlain-search, err: failed to resolve address"}""", "La recherche ne répond pas.")]
    [InlineData(500, "", "La recherche a refusé la requête (500).")]
    [InlineData(500, """{"title":"An error occurred while processing your request.","status":500}""", "La recherche a refusé la requête (500).")]
    [InlineData(404, "", "La recherche a refusé la requête (404).")]
    [InlineData(400, """{"title":"Bad Request","status":400}""", "La recherche a refusé la requête (400).")]
    public async Task A_failed_answer_is_the_exception_the_in_process_port_would_have_thrown(int status, string body, string message)
    {
        var sidecar = new ScriptedSidecar((_, _) => Task.FromResult(Reply((HttpStatusCode)status, body)));
        using var provider = DaprSearchClient.Build(sidecar);

        foreach (var call in Operations(provider.GetRequiredService<ISectionSearch>(), CancellationToken.None))
        {
            var error = await Assert.ThrowsAsync<SearchUnavailableException>(call);
            Assert.Equal(message, error.Message);
        }
    }

    [Fact]
    public async Task A_sidecar_that_cannot_be_reached_is_a_search_that_does_not_answer()
    {
        var sidecar = new ScriptedSidecar((_, _) => throw new HttpRequestException("Connection refused"));
        using var provider = DaprSearchClient.Build(sidecar);

        foreach (var call in Operations(provider.GetRequiredService<ISectionSearch>(), CancellationToken.None))
        {
            var error = await Assert.ThrowsAsync<SearchUnavailableException>(call);
            Assert.Equal("La recherche ne répond pas.", error.Message);
            Assert.IsType<HttpRequestException>(error.InnerException);
        }
    }

    [Theory]
    [InlineData("application/json", "not json")]
    [InlineData("application/json", "")]
    [InlineData("application/json", "null")]
    [InlineData("application/json", """{"hits":"none"}""")]
    [InlineData("text/html", "<html></html>")]
    public async Task An_answer_that_cannot_be_read_is_reported_as_such(string contentType, string body)
    {
        var sidecar = new ScriptedSidecar((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, contentType),
        }));
        using var provider = DaprSearchClient.Build(sidecar);

        var error = await Assert.ThrowsAsync<SearchUnavailableException>(
            () => provider.GetRequiredService<ISectionSearch>().SearchAsync("attaque", SearchMode.Keyword, 5));

        Assert.Equal("La recherche a renvoyé une réponse illisible.", error.Message);
    }

    [Theory]
    [InlineData("query", "Search:QueryTimeoutSeconds", "Search:IndexTimeoutSeconds")]
    [InlineData("index", "Search:IndexTimeoutSeconds", "Search:QueryTimeoutSeconds")]
    [InlineData("replace", "Search:IndexTimeoutSeconds", "Search:QueryTimeoutSeconds")]
    public async Task A_call_that_is_not_answered_ends_within_its_own_budget(string operation, string budget, string other)
    {
        var sidecar = new ScriptedSidecar(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });
        using var provider = DaprSearchClient.Build(sidecar, (budget, "1"), (other, "120"));
        var port = provider.GetRequiredService<ISectionSearch>();
        // A budget that is swapped or ignored is caught by the guard, instead of being waited for.
        using var guard = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var clock = Stopwatch.StartNew();

        var error = await Assert.ThrowsAsync<SearchUnavailableException>(() => Operation(port, operation, guard.Token));

        Assert.Equal("La recherche ne répond pas à temps.", error.Message);
        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(0.8), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task The_cancellation_of_the_caller_is_not_reported_as_a_search_that_is_too_slow()
    {
        var sidecar = new ScriptedSidecar(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        });
        using var provider = DaprSearchClient.Build(sidecar);
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.GetRequiredService<ISectionSearch>().SearchAsync("attaque", SearchMode.Keyword, 5, ct: caller.Token));
    }

    [Fact]
    public async Task The_trace_context_of_the_caller_is_forwarded_and_only_then()
    {
        var sidecar = new ScriptedSidecar((request, _) => Task.FromResult(Answer(request)));
        using var provider = DaprSearchClient.Build(sidecar);
        var port = provider.GetRequiredService<ISectionSearch>();
        using var source = new ActivitySource("MerlAIn.Tests.Caller");
        using var listener = new ActivityListener
        {
            ShouldListenTo = candidate => candidate.Name == source.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);

        await port.SearchAsync("attaque", SearchMode.Keyword, 5);
        using (var caller = source.StartActivity("caller"))
        {
            Assert.NotNull(caller);
            await port.SearchAsync("attaque", SearchMode.Keyword, 5);
            await port.IndexAsync([Passage]);

            Assert.Equal([null, caller.Id, caller.Id], sidecar.Calls.Select(call => call.TraceParent));
        }
    }

    private static Func<Task>[] Operations(ISectionSearch port, CancellationToken ct) =>
        [.. new[] { "query", "index", "replace" }.Select(operation => (Func<Task>)(() => Operation(port, operation, ct)))];

    private static Task Operation(ISectionSearch port, string operation, CancellationToken ct) => operation switch
    {
        "query" => port.SearchAsync("attaque", SearchMode.Keyword, 5, ct: ct),
        "index" => port.IndexAsync([Passage], ct),
        _ => port.ReplaceBookAsync(Book, [Passage], ct),
    };

    /// <summary>What the service answers: hits for a query, nothing for a write.</summary>
    private static HttpResponseMessage Answer(HttpRequestMessage request) =>
        request.RequestUri!.AbsolutePath.EndsWith("/queries", StringComparison.Ordinal)
            ? Reply(HttpStatusCode.OK, """{"hits":[],"mode":"Hybrid","notice":null}""")
            : new HttpResponseMessage(HttpStatusCode.NoContent);

    private static HttpResponseMessage Reply(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json"),
    };

    private sealed record Call(string Method, string Uri, string Body, string? TraceParent);

    /// <summary>The sidecar of the process: records what it is sent, and answers as the script says.</summary>
    private sealed class ScriptedSidecar(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        public List<Call> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add(new Call(
                request.Method.Method,
                request.RequestUri!.ToString(),
                request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken),
                request.Headers.TryGetValues("traceparent", out var values) ? values.Single() : null));
            return await answer(request, cancellationToken);
        }
    }
}
