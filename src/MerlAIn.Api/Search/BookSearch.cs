using MerlAIn.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Search;

/// <summary>One passage of an imported book, with everything needed to cite and open it.</summary>
public sealed record Citation(
    Guid BookId,
    string BookTitle,
    string Game,
    string Edition,
    string Language,
    int Page,
    string Heading,
    string Excerpt,
    double Score);

/// <summary>Cited passages, most relevant first; with several queries, interleaved by rank.</summary>
public sealed record BookSearchResult(SearchMode Mode, string? Notice, IReadOnlyList<Citation> Citations);

/// <summary>Search over the imported books, shared by the API, the agent's tool and the conversation.</summary>
public sealed class BookSearch(ISectionSearch search, MerlAInDbContext db, IOptions<SearchOptions> options)
{
    /// <summary>Throws <see cref="SearchUnavailableException"/> when the engine cannot serve the query.</summary>
    public Task<BookSearchResult> SearchAsync(
        string query, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default) =>
        SearchManyAsync([query], mode, limit, semanticRatio, ct);

    /// <summary>
    /// Agentic retrieval: one search per query (intent), run in parallel, then merged by rank so that
    /// a query with lower scores is not crowded out by the others.
    /// </summary>
    public async Task<BookSearchResult> SearchManyAsync(
        IReadOnlyList<string> queries, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default)
    {
        var results = await Task.WhenAll(queries.Select(q => search.SearchAsync(q, mode, limit, semanticRatio, ct)));
        // Within one query a page counts once; two intents may still keep two sections of the same page.
        var ranked = results.Select(r => r.Hits
            .Where(h => h.Score >= options.Value.MinScore)
            .OrderByDescending(h => h.Score)
            .DistinctBy(h => (h.Section.BookId, h.Section.Page))
            .ToList()).ToList();
        var hits = Enumerable.Range(0, ranked.Select(r => r.Count).DefaultIfEmpty().Max())
            .SelectMany(rank => ranked.Where(r => rank < r.Count).Select(r => r[rank]))
            .DistinctBy(h => h.Section.Id)
            .Take(limit)
            .ToList();
        var usedMode = results.Any(r => r.Mode == SearchMode.Keyword) ? SearchMode.Keyword : mode;
        var notice = results.Select(r => r.Notice).FirstOrDefault(n => n is not null);
        return new BookSearchResult(usedMode, notice, await ToCitationsAsync(hits, ct));
    }

    private async Task<List<Citation>> ToCitationsAsync(IReadOnlyList<SearchHit> hits, CancellationToken ct)
    {
        var ids = hits.Select(h => h.Section.BookId).Distinct().ToList();
        var books = await db.Books.AsNoTracking().Where(b => ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        return hits
            .Where(h => books.ContainsKey(h.Section.BookId))
            .Select(h =>
            {
                var book = books[h.Section.BookId];
                return new Citation(
                    book.Id,
                    book.Title,
                    book.Game,
                    book.Edition,
                    book.Language,
                    h.Section.Page,
                    h.Section.Heading,
                    h.Section.Text,
                    Math.Round(h.Score, 3));
            })
            .ToList();
    }
}
