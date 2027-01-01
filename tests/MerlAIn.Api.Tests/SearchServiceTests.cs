using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MerlAIn.Api.Search;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;

namespace MerlAIn.Api.Tests;

/// <summary>The search service: the routes it serves, to whom, and what it answers when the engine cannot.</summary>
public class SearchServiceTests
{
    private static readonly Guid Book = Guid.Parse("3f2b8c1e-5d4a-4e7b-9c0d-1a2b3c4d5e6f");

    private static readonly SearchQueryRequest Query = new("combat", SearchMode.Keyword, 5);

    [Fact]
    public async Task The_service_serves_the_search_port_and_its_liveness_and_nothing_else()
    {
        await using var app = await SearchServiceHost.StartAsync(new RecordingSearch());

        var routes = Endpoints(app).Select(endpoint =>
            $"{string.Join(',', endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods)} {endpoint.RoutePattern.RawText}");

        Assert.Equal(
        [
            "GET /health",
            "POST /internal/search/v1/queries",
            "POST /internal/search/v1/sections",
            "PUT /internal/search/v1/books/{bookId:guid}/sections",
        ], routes.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_service_answers_without_a_session_even_when_the_engine_is_down()
    {
        var search = new RecordingSearch();
        await using var app = await SearchServiceHost.StartAsync(search);
        var client = app.GetTestClient();

        var query = await client.PostAsJsonAsync(SearchServiceContract.QueriesPath, Query, SearchServiceContract.Json);
        var write = await client.PostAsJsonAsync(SearchServiceContract.SectionsPath, new SearchSectionsRequest([]), SearchServiceContract.Json);
        var replace = await client.PutAsJsonAsync(SearchServiceContract.BookSectionsPath(Book), new SearchSectionsRequest([]), SearchServiceContract.Json);
        search.FailWith = "La recherche ne répond pas.";
        var health = await client.GetAsync(SearchServiceContract.HealthRoute);

        Assert.Equal(HttpStatusCode.OK, query.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, write.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, replace.StatusCode);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("""{"status":"ok"}""", await health.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("query")]
    [InlineData("index")]
    [InlineData("replace")]
    public async Task An_engine_that_cannot_serve_answers_503_with_its_message_as_the_detail(string operation)
    {
        await using var app = await SearchServiceHost.StartAsync(new RecordingSearch { FailWith = "La recherche ne répond pas." });
        var client = app.GetTestClient();

        var response = operation switch
        {
            "query" => await client.PostAsJsonAsync(SearchServiceContract.QueriesPath, Query, SearchServiceContract.Json),
            "index" => await client.PostAsJsonAsync(SearchServiceContract.SectionsPath, new SearchSectionsRequest([]), SearchServiceContract.Json),
            _ => await client.PutAsJsonAsync(SearchServiceContract.BookSectionsPath(Book), new SearchSectionsRequest([]), SearchServiceContract.Json),
        };

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(503, problem.GetProperty("status").GetInt32());
        Assert.Equal("La recherche ne répond pas.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task An_unexpected_failure_answers_500_without_its_message()
    {
        const string secret = "message of the engine";
        await using var app = await SearchServiceHost.StartAsync(new FakeSearch { Answer = _ => throw new InvalidOperationException(secret) });

        var response = await app.GetTestClient().PostAsJsonAsync(SearchServiceContract.QueriesPath, Query, SearchServiceContract.Json);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain(secret, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{"query":"combat","mode":"Lexical","limit":5}""")]
    public async Task A_body_that_cannot_be_bound_answers_400_and_reaches_nothing(string json)
    {
        var search = new RecordingSearch();
        await using var app = await SearchServiceHost.StartAsync(search);

        var response = await app.GetTestClient().PostAsync(
            SearchServiceContract.QueriesPath, new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(search.Queries);
    }

    [Fact]
    public async Task The_routes_that_take_a_body_accept_as_much_as_the_sidecars_let_through()
    {
        await using var app = await SearchServiceHost.StartAsync(new RecordingSearch());

        var limits = Endpoints(app)
            .Where(endpoint => endpoint.RoutePattern.RawText != SearchServiceContract.HealthRoute)
            .Select(endpoint => endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize)
            .ToList();

        Assert.Equal(3, limits.Count);
        Assert.All(limits, limit => Assert.Equal(64L * 1024 * 1024, limit));
    }

    private static IEnumerable<RouteEndpoint> Endpoints(WebApplication app) =>
        ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>();
}
