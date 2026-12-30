using System.ComponentModel;
using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using MerlAIn.Api.Search;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace MerlAIn.Api.Agent;

/// <summary>The MCP search tool is unavailable; never treat this as an empty search.</summary>
public sealed class ToolUnavailableException(Exception? inner = null)
    : Exception("L'outil de recherche MCP est indisponible.", inner);

/// <summary>What the search tool returns across the MCP transport.</summary>
public sealed record ToolPassages(string? Notice, IReadOnlyList<Citation> Passages);

/// <summary>Collects what one agent turn retrieved, on the agent side of the MCP transport.</summary>
public sealed class RulesTurn
{
    private static readonly AsyncLocal<RulesTurn?> Current = new();
    private readonly List<(string Id, Citation Passage)> _passages = [];
    private readonly List<string> _searches = [];

    public static RulesTurn Begin() => Current.Value = new RulesTurn();

    public static RulesTurn? Ambient => Current.Value;

    public int Calls { get; set; }

    public bool SearchFailed { get; set; }

    public string? Notice { get; set; }

    /// <summary>Retrieved sections with the identifiers given to the model.</summary>
    public IReadOnlyList<(string Id, Citation Passage)> Passages => _passages;

    /// <summary>Queries the agent searched, one per intent, in the order first asked.</summary>
    public IReadOnlyList<string> Searches => _searches;

    public void Searched(IEnumerable<string> queries) =>
        _searches.AddRange(queries.Where(q => !_searches.Contains(q, StringComparer.OrdinalIgnoreCase)).ToList());

    /// <summary>Returns the identifier of the section, the same one if it was already retrieved.</summary>
    public string Register(Citation passage)
    {
        foreach (var (id, known) in _passages)
        {
            if (known.BookId == passage.BookId && known.Page == passage.Page
                && known.Heading == passage.Heading && known.Excerpt == passage.Excerpt)
            {
                return id;
            }
        }

        var next = $"P{_passages.Count + 1}";
        _passages.Add((next, passage));
        return next;
    }
}

/// <summary>Local MCP server and client linked in memory; its only tool searches the imported books.</summary>
public sealed class RulesToolGateway(IServiceScopeFactory scopes, ILoggerFactory loggers) : IAsyncDisposable
{
    public const string SearchToolName = "search_rules";
    public const string ToolDescription =
        "Recherche en lecture seule dans les livres de règles importés : une recherche par requête, "
        + "résultats fusionnés. Renvoie des sections avec leur référence, ou AUCUNE PREUVE.";
    public const string NoEvidence = "AUCUNE PREUVE : aucune section des livres importés ne répond à la recherche.";
    public const string FailurePrefix = "ERREUR OUTIL :";
    public const int MaxQueries = 4;
    private const string QueriesDescription =
        "Une requête courte par intention de la question, dans la langue du livre (4 au maximum).";
    private const int MaxQueryLength = 2000;

    private readonly ILogger _logger = loggers.CreateLogger<RulesToolGateway>();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private McpClient? _client;
    private McpServer? _server;
    private Task? _serving;

    /// <summary>Runs before connecting; lets tests make the tool unavailable.</summary>
    public Action? BeforeConnect { get; init; }

    public async Task EnsureAvailableAsync(CancellationToken ct = default)
    {
        try
        {
            var client = await ConnectAsync(ct);
            var tools = await client.ListToolsAsync(cancellationToken: ct);
            if (!tools.Any(t => t.Name == SearchToolName))
            {
                throw new InvalidOperationException($"{SearchToolName} is not exposed by the MCP server.");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "MCP search server unavailable.");
            await ResetAsync();
            throw new ToolUnavailableException(ex);
        }
    }

    /// <summary>Calls the tool; failures come back as an explicit error, never as "no result".</summary>
    public async Task<string> SearchAsync(IReadOnlyList<string>? queries, CancellationToken ct = default)
    {
        var wanted = (queries ?? [])
            .Select(q => q?.Trim() ?? "")
            .Where(q => q.Length > 0)
            .Select(q => q.Length > MaxQueryLength ? q[..MaxQueryLength] : q)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxQueries)
            .ToArray();
        if (wanted.Length == 0)
        {
            return $"{FailurePrefix} aucune requête à rechercher : donne au moins une requête.";
        }

        var turn = RulesTurn.Ambient;
        if (turn is not null)
        {
            turn.Calls++;
            turn.Searched(wanted);
        }

        var asked = string.Join(" | ", wanted);
        try
        {
            var client = await ConnectAsync(ct);
            var result = await client.CallToolAsync(
                SearchToolName,
                new Dictionary<string, object?> { ["queries"] = wanted },
                cancellationToken: ct);
            if (result.IsError != true)
            {
                var json = string.Concat(result.Content.OfType<TextContentBlock>().Select(c => c.Text));
                var found = JsonSerializer.Deserialize<ToolPassages>(json, JsonSerializerOptions.Web)
                    ?? throw new JsonException("Empty tool result.");
                return Describe(asked, found, turn);
            }

            _logger.LogError("MCP search tool returned an error for {Count} queries.", wanted.Length);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "MCP search call failed for {Count} queries.", wanted.Length);
            await ResetAsync();
        }

        if (turn is not null)
        {
            turn.SearchFailed = true;
        }

        return $"{FailurePrefix} la recherche a échoué. Dis-le clairement et ne réponds pas de mémoire.";
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        _stop.Dispose();
    }

    /// <summary>
    /// Numbers the passages for the model and logs the references, never the passage text.
    /// Queries derive from the GM's question, which is never persisted, so they are logged at Debug only.
    /// </summary>
    private string Describe(string asked, ToolPassages found, RulesTurn? turn)
    {
        var text = new StringBuilder();
        var references = new List<string>();
        foreach (var passage in found.Passages)
        {
            var id = turn?.Register(passage) ?? $"P{references.Count + 1}";
            references.Add($"{id}={passage.BookId:N} p.{passage.Page}");
            text.Append('[').Append(id).Append("] ").Append(passage.BookTitle)
                .Append(" (").Append(passage.Game).Append(' ').Append(passage.Edition).Append(", ").Append(passage.Language)
                .Append("), p. ").Append(passage.Page).Append(" — ").AppendLine(passage.Heading)
                .AppendLine(passage.Excerpt).AppendLine();
        }

        _logger.LogDebug("search_rules queries: {Queries}.", asked);
        _logger.LogInformation("search_rules returned {References}.", string.Join(", ", references));
        if (turn is not null)
        {
            turn.Notice ??= found.Notice;
        }

        return references.Count == 0 ? NoEvidence : text.ToString().TrimEnd();
    }

    private async Task<McpClient> ConnectAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            if (_client is not null)
            {
                return _client;
            }

            BeforeConnect?.Invoke();
            var toServer = new Pipe();
            var toClient = new Pipe();
            _server = McpServer.Create(
                new StreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream(), "merlain-rules", loggers),
                new McpServerOptions { ToolCollection = [CreateTool()] },
                loggers);
            _serving = _server.RunAsync(_stop.Token);
            try
            {
                return _client = await McpClient.CreateAsync(
                    new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream(), loggers),
                    cancellationToken: ct);
            }
            catch
            {
                await CloseAsync();
                throw;
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    // Read-only, with a new DI scope per call: the gateway is a singleton, the search service is not.
    private McpServerTool CreateTool() => McpServerTool.Create(
        async ([Description(QueriesDescription)] string[] queries, CancellationToken ct) =>
        {
            await using var scope = scopes.CreateAsyncScope();
            var search = scope.ServiceProvider.GetRequiredService<BookSearch>();
            // Three passages per intent, within a budget the model can read.
            var limit = Math.Clamp(queries.Length * 3, 6, 10);
            var result = await search.SearchManyAsync(queries, SearchMode.Hybrid, limit, ct: ct);
            return JsonSerializer.Serialize(new ToolPassages(result.Notice, result.Citations), JsonSerializerOptions.Web);
        },
        new McpServerToolCreateOptions { Name = SearchToolName, Description = ToolDescription, ReadOnly = true });

    private async Task ResetAsync()
    {
        await _lock.WaitAsync();
        try
        {
            await CloseAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    // The caller holds _lock.
    private async Task CloseAsync()
    {
        var (client, server, serving) = (_client, _server, _serving);
        (_client, _server, _serving) = (null, null, null);
        if (client is not null)
        {
            await client.DisposeAsync();
        }

        if (server is not null)
        {
            await server.DisposeAsync();
        }

        if (serving is not null)
        {
            try
            {
                await serving;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "MCP server stopped.");
            }
        }
    }
}
