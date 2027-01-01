using System.Net;
using MerlAIn.Api.Search;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

/// <summary>
/// What a caller of the search port can rely on, whichever way the port is reached (ADR 0011): the same assertions run
/// on the engine called in-process and on the Dapr client, a simulated sidecar and the search service, over the same
/// backing port. The subclasses only say how a caller reaches the backing port.
/// </summary>
public abstract class SectionSearchContractTests : IAsyncLifetime
{
    private static readonly Guid Rules = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Setting = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly List<IAsyncDisposable> _running = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var running in _running)
        {
            await running.DisposeAsync();
        }
    }

    /// <summary>The port a caller is given over <paramref name="backing"/>, and what has to be disposed once the test is over.</summary>
    protected abstract Task<(ISectionSearch Port, IAsyncDisposable? Running)> ConnectAsync(ISectionSearch backing);

    [Fact]
    public async Task Passages_are_found_with_their_text_score_and_mode()
    {
        var backing = new RecordingSearch();
        var port = await Connect(backing);
        var combat = Section("combat", Rules, 12, "Le combat commence par l'initiative.");
        var magie = Section("magie", Rules, 40, "La magie coûte de l'espoir.");

        var before = await port.SearchAsync("combat", SearchMode.Keyword, 5);
        await port.IndexAsync([combat, magie]);
        var results = await port.SearchAsync("combat", SearchMode.Keyword, 5);

        Assert.Empty(before.Hits);
        Assert.Equal(SearchMode.Keyword, results.Mode);
        Assert.Null(results.Notice);
        var hit = Assert.Single(results.Hits);
        Assert.Equal(combat, hit.Section);
        Assert.Equal(backing.Score, hit.Score);
    }

    [Theory]
    [InlineData(SearchMode.Keyword, null)]
    [InlineData(SearchMode.Semantic, null)]
    [InlineData(SearchMode.Hybrid, null)]
    [InlineData(SearchMode.Hybrid, 0.35)]
    [InlineData(SearchMode.Hybrid, 0.0)]
    public async Task The_mode_the_limit_and_the_semantic_ratio_reach_the_engine_as_given(SearchMode mode, double? ratio)
    {
        var backing = new RecordingSearch();
        var port = await Connect(backing);

        var results = await port.SearchAsync("combat", mode, 7, ratio);

        Assert.Equal(mode, results.Mode);
        Assert.Equal(new SearchQueryRequest("combat", mode, 7, ratio), Assert.Single(backing.Queries));
    }

    [Fact]
    public async Task A_notice_and_the_mode_that_was_really_used_come_back_with_the_hits()
    {
        var backing = new RecordingSearch { Notice = "Recherche par le sens indisponible : recherche plein texte seulement." };
        var port = await Connect(backing);
        await port.IndexAsync([Section("combat", Rules, 12, "Le combat commence par l'initiative.")]);

        var results = await port.SearchAsync("combat", SearchMode.Hybrid, 5);

        Assert.Equal(SearchMode.Keyword, results.Mode);
        Assert.Equal(backing.Notice, results.Notice);
        Assert.Single(results.Hits);
    }

    [Fact]
    public async Task Replacing_a_book_keeps_only_the_given_passages_of_that_book()
    {
        var backing = new RecordingSearch();
        var port = await Connect(backing);
        await port.IndexAsync([Section("rules-1", Rules, 1), Section("rules-2", Rules, 2), Section("setting-1", Setting, 1)]);

        await port.ReplaceBookAsync(Rules, [Section("rules-2", Rules, 2, "Nouveau texte."), Section("rules-3", Rules, 3)]);

        Assert.Equal(["rules-2", "rules-3", "setting-1"], backing.Indexed.Select(s => s.Id).Order(StringComparer.Ordinal));
        Assert.Equal("Nouveau texte.", backing.Indexed.Single(s => s.Id == "rules-2").Text);
    }

    [Fact]
    public async Task Replacing_a_book_with_no_passages_removes_the_book()
    {
        var backing = new RecordingSearch();
        var port = await Connect(backing);
        await port.IndexAsync([Section("rules-1", Rules, 1), Section("setting-1", Setting, 1)]);

        await port.ReplaceBookAsync(Rules, []);

        Assert.Equal(["setting-1"], backing.Indexed.Select(s => s.Id));
    }

    [Fact]
    public async Task A_batch_of_several_megabytes_goes_through()
    {
        var backing = new RecordingSearch();
        var port = await Connect(backing);
        var text = new string('a', 5000);

        await port.ReplaceBookAsync(Rules, [.. Enumerable.Range(0, 1000).Select(i => Section($"big-{i}", Rules, i, text))]);

        Assert.Equal(1000, backing.Indexed.Count);
        Assert.All(backing.Indexed, section => Assert.Equal(text, section.Text));
    }

    [Fact]
    public async Task Every_field_of_a_passage_survives()
    {
        var backing = new RecordingSearch();
        var port = await Connect(backing);
        var section = new SearchSection("p-é/1", Guid.NewGuid(), 42, "L'épée d'Éowyn", "« Texte » cité — été ✓ 日本語\nSeconde ligne\t\"entre guillemets\"")
        {
            H1 = "Chapitre I",
            H2 = "Magie ✦",
            H3 = "Épées",
        };

        await port.IndexAsync([section]);
        var results = await port.SearchAsync("cité", SearchMode.Keyword, 5);

        Assert.Equal(section, Assert.Single(backing.Indexed));
        Assert.Equal(section, Assert.Single(results.Hits).Section);
    }

    [Theory]
    [InlineData("query refused", "La recherche est indisponible (500).")]
    [InlineData("write refused", "La recherche a refusé la requête (400).")]
    [InlineData("write failed", "L'indexation a échoué ; relancez l'indexation du livre.")]
    [InlineData("engine down", "La recherche ne répond pas.")]
    public async Task An_engine_that_cannot_serve_gives_the_same_message_whichever_way_it_is_reached(string failure, string message)
    {
        var engine = new MeilisearchSectionSearch(
            new StubFactory(new StubHandler(request => Engine(request, failure))),
            Options.Create(new SearchOptions()),
            NullLogger<MeilisearchSectionSearch>.Instance);
        var port = await Connect(engine);

        var error = await Assert.ThrowsAsync<SearchUnavailableException>(() => failure switch
        {
            "query refused" or "engine down" => port.SearchAsync("combat", SearchMode.Keyword, 5),
            "write refused" => port.IndexAsync([Section("a", Rules, 1)]),
            _ => port.ReplaceBookAsync(Rules, [Section("a", Rules, 1)]),
        });

        Assert.Equal(message, error.Message);
    }

    [Fact]
    public async Task A_call_made_with_a_cancelled_token_is_cancelled_and_reaches_nothing()
    {
        var backing = new RecordingSearch();
        var port = await Connect(backing);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => port.SearchAsync("combat", SearchMode.Keyword, 5, ct: cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => port.IndexAsync([Section("a", Rules, 1)], cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => port.ReplaceBookAsync(Rules, [], cancelled.Token));

        Assert.Empty(backing.Queries);
        Assert.Empty(backing.Indexed);
    }

    private async Task<ISectionSearch> Connect(ISectionSearch backing)
    {
        var (port, running) = await ConnectAsync(backing);
        if (running is not null)
        {
            _running.Add(running);
        }

        return port;
    }

    private static SearchSection Section(string id, Guid book, int page, string text = "Texte.") =>
        new(id, book, page, "Titre", text);

    /// <summary>A Meilisearch that answers like the real one, except for the one thing that goes wrong.</summary>
    private static HttpResponseMessage Engine(HttpRequestMessage request, string failure)
    {
        if (failure == "engine down")
        {
            throw new HttpRequestException("Connection refused");
        }

        var path = request.RequestUri!.AbsolutePath;
        if (path.StartsWith("/tasks/", StringComparison.Ordinal))
        {
            return Json(failure == "write failed" ? """{"status":"failed"}""" : """{"status":"succeeded"}""");
        }

        if (path.EndsWith("/search", StringComparison.Ordinal))
        {
            return failure == "query refused" ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : Json("""{"hits":[]}""");
        }

        if (path.EndsWith("/documents", StringComparison.Ordinal) && failure == "write refused")
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        // The index exists, and everything else that is written is a task.
        return Json(request.Method == HttpMethod.Get ? "{}" : """{"taskUid":1}""");
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
}

/// <summary>The engine is called by the caller itself: the port is the backing port.</summary>
public sealed class InProcessSectionSearchContractTests : SectionSearchContractTests
{
    protected override Task<(ISectionSearch Port, IAsyncDisposable? Running)> ConnectAsync(ISectionSearch backing) =>
        Task.FromResult<(ISectionSearch, IAsyncDisposable?)>((backing, null));
}

/// <summary>The caller reaches the engine through the Dapr client, a simulated sidecar and the routes of the search service.</summary>
public sealed class DaprSectionSearchContractTests : SectionSearchContractTests
{
    protected override async Task<(ISectionSearch Port, IAsyncDisposable? Running)> ConnectAsync(ISectionSearch backing)
    {
        var service = await SearchServiceHost.StartAsync(backing);
        var provider = DaprSearchClient.Build(new SimulatedSidecar("merlain-search", service.GetTestClient()));
        return (provider.GetRequiredService<ISectionSearch>(), new Running(provider, service));
    }

    private sealed class Running(ServiceProvider provider, WebApplication service) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await provider.DisposeAsync();
            await service.DisposeAsync();
        }
    }
}
