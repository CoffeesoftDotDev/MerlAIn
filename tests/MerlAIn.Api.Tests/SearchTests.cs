using System.Net;
using System.Text;
using MerlAIn.Api.Books;
using MerlAIn.Api.Search;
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
