using System.Text.Json;
using MerlAIn.Api.Agent;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Answers;

public static class AnswerStatus
{
    /// <summary>The model interpreted the quoted passage.</summary>
    public const string Answered = "answered";

    /// <summary>Passages only: no model, or the model failed.</summary>
    public const string Passages = "passages";

    public const string NoReliableAnswer = "no_reliable_answer";
}

public sealed record Citation(Guid BookId, string BookTitle, string Language, int Page, string Heading, string Excerpt, double Score);

public sealed record FormItem(string Label, string Value);

/// <summary>Shape of a formed answer: number with conditions, cases, steps, or yes/no.</summary>
public sealed record AnswerForm(string Kind, string Headline, IReadOnlyList<FormItem> Items);

/// <summary>
/// The UI shows: form (if any), then the book quote, then the interpretation and the reference.
/// Quotes always come from retrieved passages, never from model text.
/// </summary>
public sealed record Answer(
    string Status,
    AnswerForm? Form,
    Citation? Quote,
    string? Interpretation,
    IReadOnlyList<Citation> Citations,
    string? Notice);

/// <summary>Retrieves passages and, when a model is available, interprets them.</summary>
public sealed class AnswerService(
    ISectionSearch search,
    IAnswerInterpreter interpreter,
    MerlAInDbContext db,
    IOptions<SearchOptions> options,
    ILogger<AnswerService> logger)
{
    private const int Retrieved = 8;
    private const int SentToModel = 6;

    public async Task<Answer> AskAsync(string question, IReadOnlyList<string> previousQuestions, CancellationToken ct = default)
    {
        SearchResults results;
        try
        {
            results = await search.SearchAsync(question, SearchMode.Hybrid, Retrieved, ct: ct);
            var relevant = Relevant(results);
            // A short follow-up ("and for elves?") needs the previous question to be found.
            if (relevant.Count == 0 && previousQuestions.Count > 0)
            {
                results = await search.SearchAsync($"{previousQuestions[^1]} {question}", SearchMode.Hybrid, Retrieved, ct: ct);
            }
        }
        catch (SearchUnavailableException ex)
        {
            return new Answer(AnswerStatus.NoReliableAnswer, null, null, null, [],
                $"{ex.Message} La consultation des PDF reste possible.");
        }

        var citations = await ToCitationsAsync(Relevant(results), ct);
        if (citations.Count == 0)
        {
            return NotFound(results.Notice);
        }

        if (!interpreter.IsAvailable)
        {
            return PassagesOnly(citations, Join(results.Notice, "Aucun fournisseur de modèle : voici les passages trouvés, sans interprétation."));
        }

        var passages = citations.Take(SentToModel)
            .Select((c, i) => new Passage($"P{i + 1}", c.BookTitle, c.Page, c.Heading, c.Excerpt))
            .ToList();
        Interpretation interpretation;
        try
        {
            interpretation = await interpreter.InterpretAsync(question, previousQuestions, passages, ct);
        }
        catch (Exception ex) when (ModelErrors.IsProviderError(ex) || ex is JsonException)
        {
            if (ct.IsCancellationRequested)
            {
                throw;
            }

            logger.LogWarning(ex, "The model provider failed; showing passages only.");
            var reason = ex is JsonException ? "La réponse du modèle est illisible." : ModelErrors.Describe(ex);
            return PassagesOnly(citations, Join(results.Notice, reason));
        }

        if (!interpretation.Supported)
        {
            return NotFound(results.Notice);
        }

        var used = (interpretation.PassageIds ?? [])
            .Select(id => passages.FindIndex(p => p.Id.Equals(id?.Trim(), StringComparison.OrdinalIgnoreCase)))
            .Where(i => i >= 0)
            .Distinct()
            .Select(i => citations[i])
            .ToList();
        if (used.Count == 0)
        {
            return PassagesOnly(citations, Join(results.Notice, "Le modèle n'a désigné aucun passage : voici ceux trouvés."));
        }

        var (quoted, quote) = SelectQuote(used, interpretation.Quote);
        // The quoted page leads; the other pages follow by relevance.
        var ordered = new List<Citation> { quoted };
        ordered.AddRange(used.Where(c => c != quoted).OrderByDescending(c => c.Score));
        return new Answer(
            AnswerStatus.Answered,
            ToForm(interpretation),
            quoted with { Excerpt = quote },
            string.IsNullOrWhiteSpace(interpretation.Text) ? null : interpretation.Text.Trim(),
            ordered,
            results.Notice);
    }

    /// <summary>Uses the model's quote only when it is a verbatim part of a used passage.</summary>
    public static (Citation Source, string Quote) SelectQuote(IReadOnlyList<Citation> used, string? modelQuote)
    {
        var wanted = Normalize(modelQuote ?? "");
        if (wanted.Length >= 15)
        {
            foreach (var citation in used)
            {
                if (Normalize(citation.Excerpt).Contains(wanted, StringComparison.Ordinal))
                {
                    return (citation, modelQuote!.Trim());
                }
            }
        }

        return (used[0], used[0].Excerpt);
    }

    private static AnswerForm? ToForm(Interpretation interpretation)
    {
        var kind = interpretation.Form?.Trim().ToLowerInvariant();
        if (kind is not ("number" or "cases" or "steps" or "yes_no") || string.IsNullOrWhiteSpace(interpretation.Headline))
        {
            return null;
        }

        var items = (interpretation.Items ?? [])
            .Where(i => !string.IsNullOrWhiteSpace(i.Value) || !string.IsNullOrWhiteSpace(i.Label))
            .ToList();
        return new AnswerForm(kind, interpretation.Headline.Trim(), items);
    }

    private IReadOnlyList<SearchHit> Relevant(SearchResults results) =>
        results.Hits.Where(h => h.Score >= options.Value.MinScore).OrderByDescending(h => h.Score).ToList();

    private async Task<List<Citation>> ToCitationsAsync(IReadOnlyList<SearchHit> hits, CancellationToken ct)
    {
        var ids = hits.Select(h => h.Section.BookId).Distinct().ToList();
        var books = await db.Books.Where(b => ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        // One citation per page: the best passage represents it.
        return hits
            .Where(h => books.ContainsKey(h.Section.BookId))
            .GroupBy(h => (h.Section.BookId, h.Section.Page))
            .Select(g => g.First())
            .Select(h => new Citation(
                h.Section.BookId,
                books[h.Section.BookId].Title,
                books[h.Section.BookId].Language,
                h.Section.Page,
                h.Section.Heading,
                h.Section.Text,
                Math.Round(h.Score, 3)))
            .ToList();
    }

    private static Answer NotFound(string? notice) =>
        new(AnswerStatus.NoReliableAnswer, null, null, null, [], notice);

    private static Answer PassagesOnly(IReadOnlyList<Citation> citations, string? notice) =>
        new(AnswerStatus.Passages, null, citations[0], null, citations, notice);

    private static string? Join(string? first, string second) => first is null ? second : $"{first} {second}";

    private static string Normalize(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
}
