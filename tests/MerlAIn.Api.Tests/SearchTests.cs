using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MerlAIn.Api.Books;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

public class SearchTests
{
    [Fact]
    public void Chunks_keep_their_heading_and_stay_quotable()
    {
        var long_ = string.Join(' ', Enumerable.Repeat("Une phrase de règle assez longue.", 60));

        var chunks = PageChunker.Split($"# Combat\n\n<!-- image -->\n\nPremier paragraphe.\n\n## Magie\n\n{long_}");

        Assert.Equal("Combat", chunks[0].Heading);
        Assert.Equal("Premier paragraphe.", chunks[0].Text);
        Assert.All(chunks.Skip(1), c => Assert.Equal("Magie", c.Heading));
        Assert.All(chunks, c => Assert.InRange(c.Text.Length, 1, 900));
        Assert.True(chunks.Count > 2);
    }

    [Fact]
    public void Chunks_carry_the_three_heading_levels_across_pages()
    {
        var path = HeadingPath.Empty;
        PageChunker.Split("# Chapitre\n\n## Endurance et espoir\n\n### Espoir\n\nDébut de la règle.", ref path);

        var chunks = PageChunker.Split("Suite de la règle.\n\n## Ombre\n\n#### Détail\n\nAutre règle.", ref path);

        Assert.Equal(("Chapitre", "Endurance et espoir", "Espoir", "Espoir"),
            (chunks[0].H1, chunks[0].H2, chunks[0].H3, chunks[0].Heading));
        Assert.Equal(("Chapitre", "Ombre", ""), (chunks[1].H1, chunks[1].H2, chunks[1].H3));
        Assert.Contains("#### Détail", chunks[1].Text);
    }

    [Fact]
    public async Task Meilisearch_falls_back_to_keywords_when_the_embedder_fails()
    {
        var bookId = Guid.NewGuid();
        var handler = new StubHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/search"))
            {
                var body = request.Content!.ReadAsStringAsync().Result;
                return body.Contains("hybrid")
                    ? new HttpResponseMessage(HttpStatusCode.BadRequest)
                    : Json($$"""{"hits":[{"id":"a","bookId":"{{bookId:N}}","page":3,"heading":"H","text":"T","_rankingScore":0.8}]}""");
            }

            return path.StartsWith("/tasks/") ? Json("""{"status":"succeeded"}""") : Json("""{"taskUid":1}""");
        });
        var search = new MeilisearchSectionSearch(
            new StubFactory(handler),
            Options.Create(new SearchOptions()),
            NullLogger<MeilisearchSectionSearch>.Instance);

        var results = await search.SearchAsync("attaque", SearchMode.Hybrid, 5);

        Assert.Equal(SearchMode.Keyword, results.Mode);
        Assert.NotNull(results.Notice);
        var hit = Assert.Single(results.Hits);
        Assert.Equal((bookId, 3, 0.8), (hit.Section.BookId, hit.Section.Page, hit.Score));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Replacing_a_book_writes_the_new_passages_before_removing_the_stale_ones(bool indexingFails)
    {
        var bookId = Guid.NewGuid();
        var calls = new List<string>();
        var handler = new StubHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/documents/fetch"))
            {
                return Json("""{"results":[{"id":"gardé"},{"id":"périmé"}]}""");
            }

            if (path.StartsWith("/tasks/"))
            {
                return Json(indexingFails && calls.LastOrDefault() == "documents" ? """{"status":"failed"}""" : """{"status":"succeeded"}""");
            }

            if (path.Contains("/documents"))
            {
                calls.Add(path.EndsWith("/delete-batch") ? $"delete {request.Content!.ReadAsStringAsync().Result}" : "documents");
            }

            return Json("""{"taskUid":1}""");
        });
        var search = new MeilisearchSectionSearch(
            new StubFactory(handler), Options.Create(new SearchOptions()), NullLogger<MeilisearchSectionSearch>.Instance);

        var replace = search.ReplaceBookAsync(bookId, [new SearchSection("gardé", bookId, 1, "", "texte")]);

        if (indexingFails)
        {
            await Assert.ThrowsAsync<SearchUnavailableException>(() => replace);
            Assert.Equal(["documents"], calls);
        }
        else
        {
            await replace;
            Assert.Equal(["documents", """delete ["p\u00E9rim\u00E9"]"""], calls);
        }
    }

    [Fact]
    public async Task Replay_reports_expected_page_coverage_and_rejected_negatives()
    {
        var search = new FakeSearch
        {
            Answer = q => q.StartsWith("attaque")
                ? [new SearchHit(new SearchSection("a", Guid.Empty, 12, "", ""), 0.9)]
                : [],
        };

        var report = await ReplayCommand.ReportAsync(
            search,
            new SearchOptions(),
            [new("attaque furtive", [12, 13]), new("capitale de la France", [])],
            [0.5]);

        Assert.Contains("| plein texte | 50", report);
        Assert.Contains("| 1/1 |", report);
        Assert.Contains("hybride 0.5", report);
    }

    [Fact]
    public async Task Search_route_returns_cited_passages_above_the_relevance_threshold()
    {
        await using var factory = new ApiFactory();
        var book = await AddBookAsync(factory);
        factory.Search.Answer = _ =>
        [
            new SearchHit(new SearchSection("a", book, 12, "Espoir", "Texte sur l'espoir."), 0.9),
            new SearchHit(new SearchSection("b", book, 12, "Espoir", "Même page."), 0.8),
            new SearchHit(new SearchSection("c", book, 40, "Bruit", "Sans rapport."), 0.1),
        ];
        var client = await factory.SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/search", new { q = "espoir", mode = "keyword" });

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Keyword", body.GetProperty("mode").GetString());
        var hit = Assert.Single(body.GetProperty("hits").EnumerateArray());
        Assert.Equal("The One Ring", hit.GetProperty("game").GetString());
        Assert.Equal("2e", hit.GetProperty("edition").GetString());
        Assert.Equal(12, hit.GetProperty("page").GetInt32());
        Assert.Equal("Texte sur l'espoir.", hit.GetProperty("excerpt").GetString());
    }

    [Theory]
    [InlineData("""{"q":" "}""")]
    [InlineData("""{"q":"espoir","mode":"7"}""")]
    [InlineData("""{"q":"espoir","mode":"zzz"}""")]
    [InlineData("""{"q":"espoir","limit":21}""")]
    [InlineData("""{"q":"espoir","mode":"Keyword","semanticRatio":0.5}""")]
    public async Task Search_route_rejects_invalid_requests(string json)
    {
        await using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();

        var response = await client.PostAsync("/api/v1/search", new StringContent(json, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Search_route_answers_503_when_search_is_unavailable()
    {
        await using var factory = new ApiFactory();
        factory.Search.Answer = _ => throw new SearchUnavailableException("La recherche ne répond pas.");
        var client = await factory.SignedInClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/search", new { q = "espoir" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private static Task<Guid> AddBookAsync(ApiFactory factory) => factory.WithScopeAsync(async provider =>
    {
        var db = provider.GetRequiredService<MerlAInDbContext>();
        var book = new Book
        {
            Id = Guid.NewGuid(), Sha256 = "x", FileName = "tor.pdf", Title = "Règles", Game = "The One Ring",
            Edition = "2e", Language = "en", Status = BookStatus.Ready,
        };
        db.Books.Add(book);
        await db.SaveChangesAsync();
        return book.Id;
    });

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://search/") };
    }
}
