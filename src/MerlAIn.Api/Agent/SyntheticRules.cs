using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Server;

namespace MerlAIn.Api.Agent;

/// <summary>Invented rules used to prove the agent loop (issue #21); no real book content.</summary>
public sealed partial class SyntheticCorpus(string directory)
{
    public sealed record Section(string Reference, string Text);

    private static readonly HashSet<string> Ignored =
    [
        "le", "la", "les", "un", "une", "des", "du", "de", "et", "ou", "est", "que", "qui", "quel", "quelle", "comment",
        "combien", "pour", "dans", "avec", "sur", "au", "aux", "the", "an", "of", "to", "and", "or", "is", "are",
        "in", "on", "for", "with", "what", "which", "how", "does", "do", "il", "elle", "on", "je", "peut", "quand",
    ];

    public static string DefaultDirectory =>
        Environment.GetEnvironmentVariable("MERLAIN_CORPUS_DIR") is { Length: > 0 } custom
            ? custom
            : Path.Combine(AppContext.BaseDirectory, "Agent", "Corpus");

    /// <summary>Returns the best matching sections; throws when the corpus cannot be read.</summary>
    public IReadOnlyList<Section> Search(string query, int limit = 3)
    {
        var terms = Terms(query);
        if (terms.Count == 0)
        {
            return [];
        }

        return Load()
            .Select(s => (Section: s, Score: Terms(s.Reference + " " + s.Text).Intersect(terms).Count()))
            // At least half of the meaningful words must match, else there is no evidence.
            .Where(x => x.Score > 0 && x.Score * 2 >= terms.Count)
            .OrderByDescending(x => x.Score)
            .Take(limit)
            .Select(x => x.Section)
            .ToList();
    }

    private IEnumerable<Section> Load()
    {
        var files = Directory.GetFiles(directory, "*.md");
        if (files.Length == 0)
        {
            throw new FileNotFoundException("Corpus synthétique vide.");
        }

        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            var heading = "";
            var body = new StringBuilder();
            foreach (var line in File.ReadLines(file).Append("## "))
            {
                if (line.StartsWith('#'))
                {
                    if (body.ToString().Trim() is { Length: > 0 } text)
                    {
                        yield return new Section($"{Path.GetFileName(file)} § {heading}", text);
                    }

                    heading = line.TrimStart('#').Trim();
                    body.Clear();
                }
                else
                {
                    body.AppendLine(line);
                }
            }
        }
    }

    private static HashSet<string> Terms(string text)
    {
        var normalized = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var plain = new string(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        return Word().Matches(plain)
            .Select(m => m.Value.Length > 4 && m.Value.EndsWith('s') ? m.Value[..^1] : m.Value)
            .Where(w => w.Length > 2 && !Ignored.Contains(w))
            .ToHashSet();
    }

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}

/// <summary>Local, read-only MCP tool over the synthetic corpus.</summary>
[McpServerToolType]
public sealed class SyntheticRulesTools
{
    public const string SearchToolName = "search_rules";
    public const string NoEvidence = "AUCUNE PREUVE : aucune section du corpus ne répond à la question.";

    [McpServerTool(Name = SearchToolName, ReadOnly = true)]
    [Description("Recherche en lecture seule dans le corpus de règles. Renvoie des sections avec leur référence, ou AUCUNE PREUVE.")]
    public static string SearchRules([Description("La question ou les mots-clés recherchés.")] string query)
    {
        var sections = new SyntheticCorpus(SyntheticCorpus.DefaultDirectory).Search(query);
        return sections.Count == 0
            ? NoEvidence
            : string.Join("\n\n", sections.Select(s => $"[{s.Reference}]\n{s.Text}"));
    }

    /// <summary>`--mcp-server`: serves the tool over stdio; logs go to stderr only.</summary>
    public static async Task RunServerAsync()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<SyntheticRulesTools>();
        await builder.Build().RunAsync();
    }
}
