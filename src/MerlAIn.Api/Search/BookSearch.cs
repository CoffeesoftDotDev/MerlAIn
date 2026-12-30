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

/// <summary>Cited passages, most relevant first.</summary>
public sealed record BookSearchResult(SearchMode Mode, string? Notice, IReadOnlyList<Citation> Citations);

/// <summary>Search over the imported books, shared by the API, the agent's tool and the conversation.</summary>
public sealed class BookSearch(ISectionSearch search, MerlAInDbContext db, IOptions<SearchOptions> options)
{
    /// <summary>Throws <see cref="SearchUnavailableException"/> when the engine cannot serve the query.</summary>
    public async Task<BookSearchResult> SearchAsync(
        string query, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default)
    {
        var results = await search.SearchAsync(query, mode, limit, semanticRatio, ct);
        var hits = results.Hits.Where(h => h.Score >= options.Value.MinScore).OrderByDescending(h => h.Score).ToList();
        return new BookSearchResult(results.Mode, results.Notice, await ToCitationsAsync(hits, ct));
    }

    private async Task<List<Citation>> ToCitationsAsync(IReadOnlyList<SearchHit> hits, CancellationToken ct)
    {
        var ids = hits.Select(h => h.Section.BookId).Distinct().ToList();
        var books = await db.Books.AsNoTracking().Where(b => ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        // One citation per page: the best passage represents it.
        return hits
            .Where(h => books.ContainsKey(h.Section.BookId))
            .GroupBy(h => (h.Section.BookId, h.Section.Page))
            .Select(g => g.First())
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
