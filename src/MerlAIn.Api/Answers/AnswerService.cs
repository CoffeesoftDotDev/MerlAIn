using System.Text.Json;
using MerlAIn.Api.Agent;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Answers;

public static class AnswerStatus
{
    /// <summary>The model interpreted the quoted passage.</summary>
    public const string Answered = "answered";

    /// <summary>Passages only: no model, or the model or its tool failed.</summary>
    public const string Passages = "passages";

    public const string NoReliableAnswer = "no_reliable_answer";
}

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
    string? Notice,
    IReadOnlyList<string>? Searches = null);

/// <summary>Structured output asked from the agent.</summary>
public sealed record Interpretation(
    bool Supported,
    List<string>? PassageIds,
    string? Quote,
    string? Form,
    string? Headline,
    List<FormItem>? Items,
    string? Text);

/// <summary>A previous question and the interpretation given to it, if any.</summary>
public sealed record Exchange(string Question, string? Interpretation);

/// <summary>
/// Answers through the agent; without a model, or when it fails, shows the passages found (LOC-04).
/// </summary>
public sealed class AnswerService(
    AIAgent agent,
    RulesToolGateway gateway,
    BookSearch search,
    MerlAInDbContext db,
    IOptions<ModelOptions> options,
    ILogger<AnswerService> logger)
{
    private const int DirectPassages = 8;
    private const string SearchFailed = "La recherche dans les livres a échoué. La consultation des PDF reste possible.";
    private const string LimitReached = "Le modèle a atteint la limite de recherches.";

    public async Task<Answer> AskAsync(string question, IReadOnlyList<Exchange> history, CancellationToken ct = default)
    {
        var turn = RulesTurn.Begin();
        var answer = await AnswerAsync(turn, question, history, ct);
        return turn.Searches.Count == 0 ? answer : answer with { Searches = [.. turn.Searches] };
    }

    private async Task<Answer> AnswerAsync(
        RulesTurn turn, string question, IReadOnlyList<Exchange> history, CancellationToken ct)
    {
        if (!options.Value.IsConfigured)
        {
            return await PassagesFallbackAsync(question, history, turn,
                "Aucun fournisseur de modèle : voici les passages trouvés, sans interprétation.", ct);
        }

        Interpretation interpretation;
        var limitReached = false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TurnTimeoutSeconds));
        try
        {
            await gateway.EnsureAvailableAsync(timeout.Token);
            var response = await agent.RunAsync<Interpretation>(
                await MessagesAsync(question, history, ct), null, JsonSerializerOptions.Web, null, timeout.Token);
            // After the last allowed round the model is offered no tool: it can only answer or give up.
            limitReached = response.Messages.Count(m => m.Contents.OfType<FunctionCallContent>().Any()) >= RulesAgent.MaxToolRounds;
            var text = response.Messages.LastOrDefault(m => m.Role == ChatRole.Assistant)?.Text ?? "";
            interpretation = JsonSerializer.Deserialize<Interpretation>(text, JsonSerializerOptions.Web)
                ?? throw new JsonException("The model did not return the expected structure.");
        }
        catch (ToolUnavailableException ex)
        {
            return await PassagesFallbackAsync(question, history, turn, ex.Message, ct);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "The agent turn timed out.");
            return await PassagesFallbackAsync(question, history, turn,
                "Le modèle n'a pas répondu dans le temps imparti.", ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && (ModelErrors.IsProviderError(ex) || ex is JsonException))
        {
            logger.LogWarning(ex, "The model provider failed; showing passages only.");
            var reason = ex is JsonException ? limitReached ? LimitReached : "La réponse du modèle est illisible." : ModelErrors.Describe(ex);
            return await PassagesFallbackAsync(question, history, turn, reason, ct);
        }

        if (turn.Calls == 0)
        {
            return await PassagesFallbackAsync(question, history, turn,
                "Le modèle n'a pas cherché dans les livres : voici les passages trouvés.", ct);
        }

        var notice = turn.SearchFailed && turn.Passages.Count > 0
            ? Join(turn.Notice, "Une recherche a échoué : la réponse peut être incomplète.")
            : turn.Notice;
        if (limitReached)
        {
            notice = Join(notice, LimitReached);
        }

        if (turn.Passages.Count == 0)
        {
            return turn.SearchFailed ? NotFound(SearchFailed) : NotFound(notice);
        }

        if (!interpretation.Supported)
        {
            return limitReached ? PassagesOnly(Collected(turn), notice!) : NotFound(notice);
        }

        var used = (interpretation.PassageIds ?? [])
            .Select(id => turn.Passages.FirstOrDefault(p => p.Id.Equals(id?.Trim(), StringComparison.OrdinalIgnoreCase)).Passage)
            .OfType<Citation>()
            .Distinct()
            .ToList();
        if (used.Count == 0)
        {
            return PassagesOnly(Collected(turn), Join(notice, "Le modèle n'a désigné aucun passage : voici ceux trouvés."));
        }

        var (quoted, quote) = SelectQuote(used, interpretation.Quote);
        // The quoted page leads; the other pages follow by relevance, one citation per page.
        var ordered = new List<Citation> { quoted };
        ordered.AddRange(used
            .Where(c => (c.BookId, c.Page) != (quoted.BookId, quoted.Page))
            .OrderByDescending(c => c.Score)
            .DistinctBy(c => (c.BookId, c.Page)));
        return new Answer(
            AnswerStatus.Answered,
            ToForm(interpretation),
            quoted with { Excerpt = quote },
            string.IsNullOrWhiteSpace(interpretation.Text) ? null : interpretation.Text.Trim(),
            ordered,
            notice);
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

    /// <summary>Book languages, the last exchanges and the question; passage texts never re-enter.</summary>
    private async Task<List<ChatMessage>> MessagesAsync(string question, IReadOnlyList<Exchange> history, CancellationToken ct)
    {
        var languages = await db.Books.Where(b => b.Status == BookStatus.Ready)
            .Select(b => b.Language).Distinct().ToListAsync(ct);
        var messages = new List<ChatMessage>();
        if (languages.Count > 0)
        {
            messages.Add(new ChatMessage(ChatRole.System, $"Langues des livres importés : {string.Join(", ", languages.Order())}."));
        }

        foreach (var exchange in history)
        {
            messages.Add(new ChatMessage(ChatRole.User, exchange.Question));
            if (exchange.Interpretation is { } previous)
            {
                messages.Add(new ChatMessage(ChatRole.Assistant, previous));
            }
        }

        messages.Add(new ChatMessage(ChatRole.User, question));
        return messages;
    }

    /// <summary>Shows what the turn already retrieved, else searches the books directly.</summary>
    private async Task<Answer> PassagesFallbackAsync(
        string question, IReadOnlyList<Exchange> history, RulesTurn turn, string reason, CancellationToken ct)
    {
        if (turn.Passages.Count > 0)
        {
            return PassagesOnly(Collected(turn), Join(turn.Notice, reason));
        }

        BookSearchResult results;
        try
        {
            results = await search.SearchAsync(question, SearchMode.Hybrid, DirectPassages, ct: ct);
            // A short follow-up ("and for elves?") needs the previous question to be found.
            if (results.Citations.Count == 0 && history.Count > 0)
            {
                results = await search.SearchAsync($"{history[^1].Question} {question}", SearchMode.Hybrid, DirectPassages, ct: ct);
            }
        }
        catch (SearchUnavailableException ex)
        {
            return NotFound($"{ex.Message} La consultation des PDF reste possible.");
        }

        return results.Citations.Count == 0
            ? NotFound(Join(results.Notice, reason))
            : PassagesOnly(results.Citations, Join(results.Notice, reason));
    }

    private static List<Citation> Collected(RulesTurn turn) => turn.Passages
        .Select(p => p.Passage)
        .OrderByDescending(c => c.Score)
        .DistinctBy(c => (c.BookId, c.Page))
        .ToList();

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

    private static Answer NotFound(string? notice) =>
        new(AnswerStatus.NoReliableAnswer, null, null, null, [], notice);

    private static Answer PassagesOnly(IReadOnlyList<Citation> citations, string? notice) =>
        new(AnswerStatus.Passages, null, citations[0], null, citations, notice);

    private static string? Join(string? first, string second) => first is null ? second : $"{first} {second}";

    private static string Normalize(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
}
