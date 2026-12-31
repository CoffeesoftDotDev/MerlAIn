using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Search;

/// <summary>The search engine cannot serve the request; other features keep working.</summary>
public sealed class SearchUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>One searchable passage of one page, with the titles (levels 1 to 3) it falls under.</summary>
public sealed record SearchSection(string Id, Guid BookId, int Page, string Heading, string Text)
{
    public string H1 { get; init; } = "";
    public string H2 { get; init; } = "";
    public string H3 { get; init; } = "";
}

public enum SearchMode
{
    Keyword,
    Semantic,
    Hybrid,
}

public sealed record SearchHit(SearchSection Section, double Score);

/// <summary><see cref="Notice"/> explains a fallback, e.g. semantic search unavailable.</summary>
public sealed record SearchResults(IReadOnlyList<SearchHit> Hits, SearchMode Mode, string? Notice = null);

/// <summary>Retrieval behind an interface so issue #22 can swap the engine.</summary>
public interface ISectionSearch
{
    Task IndexAsync(IReadOnlyList<SearchSection> sections, CancellationToken ct = default);
    /// <summary>Makes <paramref name="sections"/> the only passages of the book, writing them before removing the others.</summary>
    Task ReplaceBookAsync(Guid bookId, IReadOnlyList<SearchSection> sections, CancellationToken ct = default);
    Task<SearchResults> SearchAsync(string query, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default);
}

/// <summary>Meilisearch through its REST API, with a local Hugging Face embedder for hybrid search.</summary>
public sealed class MeilisearchSectionSearch(
    IHttpClientFactory clients,
    IOptions<SearchOptions> options,
    ILogger<MeilisearchSectionSearch> logger) : ISectionSearch
{
    public const string HttpClientName = "meilisearch";
    private const string EmbedderName = "default";

    // Guarded: passages indexed before the heading fields would otherwise make the settings update fail.
    private const string DocumentTemplate =
        "{% if doc.h1 %}{{doc.h1}} {% endif %}{% if doc.h2 %}{{doc.h2}} {% endif %}{% if doc.h3 %}{{doc.h3}} {% endif %}{{doc.text}}";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly string[] StopWords =
    [
        "le", "la", "les", "l", "un", "une", "des", "du", "de", "d", "et", "ou", "à", "au", "aux", "en", "est", "ce",
        "que", "qui", "quoi", "quel", "quelle", "comment", "combien", "pour", "par", "sur", "dans", "avec", "il", "elle",
        "the", "a", "an", "of", "to", "and", "or", "is", "are", "in", "on", "for", "with", "what", "which", "how", "do", "does",
    ];

    private readonly SemaphoreSlim _setupLock = new(1, 1);
    private volatile bool _ready;

    private SearchOptions Options => options.Value;

    public async Task IndexAsync(IReadOnlyList<SearchSection> sections, CancellationToken ct = default)
    {
        await EnsureIndexAsync(ct);
        var documents = sections
            .Select(s => new Document(s.Id, s.BookId.ToString("N"), s.Page, s.Heading, s.H1, s.H2, s.H3, s.Text))
            .ToList();
        var task = await SendAsync(HttpMethod.Post, $"indexes/{Options.Index}/documents", documents, ct);
        await WaitAsync(task, TimeSpan.FromMinutes(10), ct);
    }

    public async Task ReplaceBookAsync(Guid bookId, IReadOnlyList<SearchSection> sections, CancellationToken ct = default)
    {
        if (sections.Count > 0)
        {
            await IndexAsync(sections, ct);
        }

        await EnsureIndexAsync(ct);
        var stale = await IndexedIdsAsync(bookId, ct);
        stale.ExceptWith(sections.Select(s => s.Id));
        if (stale.Count > 0)
        {
            var task = await SendAsync(HttpMethod.Post, $"indexes/{Options.Index}/documents/delete-batch", stale, ct);
            await WaitAsync(task, TimeSpan.FromMinutes(2), ct);
        }
    }

    private async Task<HashSet<string>> IndexedIdsAsync(Guid bookId, CancellationToken ct)
    {
        const int pageSize = 1000;
        var ids = new HashSet<string>();
        for (var offset = 0; ; offset += pageSize)
        {
            using var response = await RequestAsync(HttpMethod.Post, $"indexes/{Options.Index}/documents/fetch",
                new { filter = $"bookId = \"{bookId:N}\"", fields = new[] { "id" }, offset, limit = pageSize }, ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new SearchUnavailableException($"La recherche a refusé la requête ({(int)response.StatusCode}).");
            }

            var page = await response.Content.ReadFromJsonAsync<FetchResponse>(Json, ct);
            ids.UnionWith(page!.Results.Select(r => r.Id));
            if (page.Results.Count < pageSize)
            {
                return ids;
            }
        }
    }

    public async Task<SearchResults> SearchAsync(string query, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default)
    {
        await EnsureIndexAsync(ct);
        if (mode != SearchMode.Keyword)
        {
            var ratio = mode == SearchMode.Semantic ? 1.0 : semanticRatio ?? Options.SemanticRatio;
            var (hybrid, failure) = await QueryAsync(query, limit, new { embedder = EmbedderName, semanticRatio = ratio }, ct);
            if (hybrid is not null)
            {
                return new SearchResults(hybrid, mode);
            }

            logger.LogWarning("Semantic search unavailable: {Reason}", failure);
        }

        var (hits, error) = await QueryAsync(query, limit, null, ct);
        return hits is null
            ? throw new SearchUnavailableException($"La recherche est indisponible ({error}).")
            : new SearchResults(hits, SearchMode.Keyword, mode == SearchMode.Keyword ? null : "Recherche par le sens indisponible : recherche plein texte seulement.");
    }

    private async Task<(List<SearchHit>? Hits, string? Failure)> QueryAsync(string query, int limit, object? hybrid, CancellationToken ct)
    {
        using var response = await RequestAsync(HttpMethod.Post, $"indexes/{Options.Index}/search", new
        {
            q = query,
            limit,
            showRankingScore = true,
            matchingStrategy = "frequency",
            hybrid,
        }, ct);
        if (!response.IsSuccessStatusCode)
        {
            return (null, $"{(int)response.StatusCode}");
        }

        var body = await response.Content.ReadFromJsonAsync<SearchResponse>(Json, ct);
        return ([.. body!.Hits.Select(h => new SearchHit(
            new SearchSection(h.Id, Guid.ParseExact(h.BookId, "N"), h.Page, h.Heading, h.Text)
            {
                H1 = h.H1 ?? "",
                H2 = h.H2 ?? "",
                H3 = h.H3 ?? "",
            }, h.RankingScore))], null);
    }

    /// <summary>Creates the index and its settings once; a failed embedder leaves full-text search usable.</summary>
    private async Task EnsureIndexAsync(CancellationToken ct)
    {
        if (_ready)
        {
            return;
        }

        await _setupLock.WaitAsync(ct);
        try
        {
            if (_ready)
            {
                return;
            }

            using (var existing = await RequestAsync(HttpMethod.Get, $"indexes/{Options.Index}", null, ct))
            {
                if (existing.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    var create = await SendAsync(HttpMethod.Post, "indexes", new { uid = Options.Index, primaryKey = "id" }, ct);
                    await WaitAsync(create, TimeSpan.FromMinutes(1), ct);
                }
                else if (!existing.IsSuccessStatusCode)
                {
                    throw new SearchUnavailableException($"La recherche est indisponible ({(int)existing.StatusCode}).");
                }
            }

            var settings = await SendAsync(HttpMethod.Patch, $"indexes/{Options.Index}/settings", new
            {
                searchableAttributes = new[] { "heading", "h3", "h2", "h1", "text" },
                filterableAttributes = new[] { "bookId" },
                stopWords = StopWords,
            }, ct);
            await WaitAsync(settings, TimeSpan.FromMinutes(5), ct);

            // The first run downloads the model; queries fall back to keywords until it is ready.
            if (!string.IsNullOrWhiteSpace(Options.Embedder))
            {
                await SendAsync(HttpMethod.Patch, $"indexes/{Options.Index}/settings/embedders", new Dictionary<string, object>
                {
                    [EmbedderName] = new { source = "huggingFace", model = Options.Embedder, documentTemplate = DocumentTemplate },
                }, ct);
            }

            _ready = true;
        }
        finally
        {
            _setupLock.Release();
        }
    }

    private async Task<HttpResponseMessage> RequestAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var client = clients.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        try
        {
            return await client.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new SearchUnavailableException("La recherche ne répond pas.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new SearchUnavailableException("La recherche ne répond pas à temps.", ex);
        }
    }

    private async Task<long> SendAsync(HttpMethod method, string path, object body, CancellationToken ct)
    {
        using var response = await RequestAsync(method, path, body, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new SearchUnavailableException($"La recherche a refusé la requête ({(int)response.StatusCode}).");
        }

        var task = await response.Content.ReadFromJsonAsync<TaskReference>(Json, ct);
        return task!.TaskUid;
    }

    private async Task WaitAsync(long taskUid, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            using var response = await RequestAsync(HttpMethod.Get, $"tasks/{taskUid}", null, ct);
            var task = await response.Content.ReadFromJsonAsync<TaskState>(Json, ct);
            switch (task!.Status)
            {
                case "succeeded":
                    return;
                case "failed" or "canceled":
                    logger.LogWarning("Meilisearch task {Task} failed: {Error}", taskUid, task.Error?.Message);
                    throw new SearchUnavailableException("L'indexation a échoué ; relancez l'indexation du livre.");
            }

            await Task.Delay(500, ct);
        }

        throw new SearchUnavailableException("L'indexation prend trop de temps ; relancez-la plus tard.");
    }

    private sealed record Document(string Id, string BookId, int Page, string Heading, string H1, string H2, string H3, string Text);

    private sealed record Hit(string Id, string BookId, int Page, string Heading, string Text)
    {
        // Passages indexed before the three heading levels have none of them.
        public string? H1 { get; init; }
        public string? H2 { get; init; }
        public string? H3 { get; init; }

        [JsonPropertyName("_rankingScore")]
        public double RankingScore { get; init; }
    }

    private sealed record SearchResponse(List<Hit> Hits);

    private sealed record DocumentId(string Id);

    private sealed record FetchResponse(List<DocumentId> Results);

    private sealed record TaskReference(long TaskUid);

    private sealed record TaskError(string Message);

    private sealed record TaskState(string Status, TaskError? Error);
}
