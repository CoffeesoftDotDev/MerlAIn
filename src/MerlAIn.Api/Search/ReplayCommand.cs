using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Search;

/// <summary>A real question and the pages that answer it; no expected page means "nothing relevant".</summary>
public sealed record ReplayQuestion(string Question, int[] ExpectedPages, Guid? BookId = null);

/// <summary>
/// Replays a question file against the running index (issue #22): expected-page coverage and time per question.
/// Usage: --replay questions.json [--ratios 0.5,0.8]
/// </summary>
public static class ReplayCommand
{
    public const string Name = "--replay";
    private const int Limit = 5;

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, TextWriter output, CancellationToken ct = default)
    {
        var path = args.Length > 1 ? args[1] : null;
        if (path is null || !File.Exists(path))
        {
            await output.WriteLineAsync("Usage : --replay questions.json [--ratios 0.5,0.8]");
            return 2;
        }

        var questions = JsonSerializer.Deserialize<List<ReplayQuestion>>(await File.ReadAllTextAsync(path, ct), JsonSerializerOptions.Web) ?? [];
        if (questions.Count == 0)
        {
            await output.WriteLineAsync("Aucune question.");
            return 2;
        }

        var ratioIndex = Array.IndexOf(args, "--ratios");
        var ratios = ratioIndex >= 0 && ratioIndex + 1 < args.Length
            ? args[ratioIndex + 1].Split(',').Select(r => double.Parse(r, CultureInfo.InvariantCulture)).ToArray()
            : [0.5];

        using var scope = services.CreateScope();
        var search = scope.ServiceProvider.GetRequiredService<ISectionSearch>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<SearchOptions>>().Value;
        await output.WriteLineAsync(await ReportAsync(search, options, questions, ratios, ct));
        return 0;
    }

    public static async Task<string> ReportAsync(
        ISectionSearch search,
        SearchOptions options,
        IReadOnlyList<ReplayQuestion> questions,
        IReadOnlyList<double> ratios,
        CancellationToken ct = default)
    {
        var configurations = new List<(string Label, SearchMode Mode, double? Ratio)>
        {
            ("plein texte", SearchMode.Keyword, null),
            ("sémantique", SearchMode.Semantic, null),
        };
        configurations.AddRange(ratios.Select(r => ($"hybride {r.ToString(CultureInfo.InvariantCulture)}", SearchMode.Hybrid, (double?)r)));

        var report = new StringBuilder();
        report.AppendLine(CultureInfo.InvariantCulture, $"Index {options.Index}, embedder {options.Embedder}, seuil {options.MinScore}, {Limit} résultats.");
        report.AppendLine();
        report.AppendLine("| Configuration | # | Question | Pages attendues | Pages trouvées | Couverture | Temps (ms) |");
        report.AppendLine("|---|---|---|---|---|---|---|");

        var summary = new StringBuilder();
        summary.AppendLine("| Configuration | Couverture moyenne | Négatives écartées | Temps moyen (ms) |");
        summary.AppendLine("|---|---|---|---|");

        foreach (var (label, mode, ratio) in configurations)
        {
            var coverages = new List<double>();
            var times = new List<double>();
            var negatives = 0;
            var rejected = 0;
            for (var i = 0; i < questions.Count; i++)
            {
                var question = questions[i];
                var watch = Stopwatch.StartNew();
                var results = await search.SearchAsync(question.Question, mode, Limit, ratio, ct);
                watch.Stop();
                times.Add(watch.Elapsed.TotalMilliseconds);

                var hits = results.Hits
                    .Where(h => question.BookId is null || h.Section.BookId == question.BookId)
                    .Where(h => h.Score >= options.MinScore)
                    .ToList();
                var pages = hits.Select(h => h.Section.Page).Distinct().ToList();
                string coverage;
                if (question.ExpectedPages.Length == 0)
                {
                    negatives++;
                    rejected += pages.Count == 0 ? 1 : 0;
                    coverage = pages.Count == 0 ? "écartée" : "faux positif";
                }
                else
                {
                    var value = question.ExpectedPages.Count(pages.Contains) / (double)question.ExpectedPages.Length;
                    coverages.Add(value);
                    coverage = value.ToString("P0", CultureInfo.InvariantCulture);
                }

                var degraded = results.Mode != mode ? " (repli plein texte)" : "";
                report.AppendLine(CultureInfo.InvariantCulture,
                    $"| {label}{degraded} | {i + 1} | {question.Question.Replace('|', '/')} | {string.Join(", ", question.ExpectedPages)} | {string.Join(", ", pages)} | {coverage} | {watch.Elapsed.TotalMilliseconds:F0} |");
            }

            var mean = coverages.Count > 0 ? coverages.Average().ToString("P0", CultureInfo.InvariantCulture) : "—";
            summary.AppendLine(CultureInfo.InvariantCulture, $"| {label} | {mean} | {rejected}/{negatives} | {times.Average():F0} |");
        }

        return $"{report}{Environment.NewLine}{summary}";
    }
}
