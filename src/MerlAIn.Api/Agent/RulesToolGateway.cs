using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace MerlAIn.Api.Agent;

/// <summary>The MCP search tool is unavailable; never treat this as an empty search.</summary>
public sealed class ToolUnavailableException(Exception? inner = null)
    : Exception("L'outil de recherche MCP est indisponible.", inner);

/// <summary>Records tool failures of the current agent run so the answer can report them.</summary>
public sealed class ToolFailures
{
    private static readonly AsyncLocal<List<string>?> Current = new();

    public static List<string> Begin() => Current.Value = [];

    public static void Add(string message) => Current.Value?.Add(message);
}

/// <summary>Client of the local MCP server, started on first use over stdio.</summary>
public sealed class RulesToolGateway(ILogger<RulesToolGateway> logger) : IAsyncDisposable
{
    public const string FailurePrefix = "ERREUR OUTIL :";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private McpClient? _client;

    /// <summary>Command launching the server; overridable for tests.</summary>
    public string[] ServerArguments { get; init; } = [typeof(RulesToolGateway).Assembly.Location, "--mcp-server"];

    /// <summary>Extra environment variables of the server process.</summary>
    public Dictionary<string, string?>? ServerEnvironment { get; init; }

    public async Task EnsureAvailableAsync(CancellationToken ct = default)
    {
        try
        {
            var client = await ConnectAsync(ct);
            var tools = await client.ListToolsAsync(cancellationToken: ct);
            if (!tools.Any(t => t.Name == SyntheticRulesTools.SearchToolName))
            {
                throw new InvalidOperationException("search_rules is not exposed by the MCP server.");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "MCP search server unavailable.");
            await ResetAsync();
            throw new ToolUnavailableException(ex);
        }
    }

    /// <summary>Calls the tool; failures come back as an explicit error, never as "no result".</summary>
    public async Task<string> SearchAsync(string query, CancellationToken ct = default)
    {
        try
        {
            var client = await ConnectAsync(ct);
            var result = await client.CallToolAsync(
                SyntheticRulesTools.SearchToolName,
                new Dictionary<string, object?> { ["query"] = query },
                cancellationToken: ct);
            var text = string.Join("\n", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
            if (result.IsError != true)
            {
                return text;
            }

            logger.LogError("MCP search tool returned an error.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "MCP search call failed.");
            await ResetAsync();
        }

        ToolFailures.Add("La recherche de règles a échoué.");
        return $"{FailurePrefix} la recherche a échoué. Dis-le clairement et ne réponds pas de mémoire.";
    }

    public async ValueTask DisposeAsync() => await ResetAsync();

    private async Task<McpClient> ConnectAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            return _client ??= await McpClient.CreateAsync(
                new StdioClientTransport(new StdioClientTransportOptions
                {
                    Name = "merlain-rules",
                    Command = "dotnet",
                    Arguments = ServerArguments,
                    EnvironmentVariables = ServerEnvironment,
                }),
                cancellationToken: ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task ResetAsync()
    {
        var client = _client;
        _client = null;
        if (client is not null)
        {
            await client.DisposeAsync();
        }
    }
}
