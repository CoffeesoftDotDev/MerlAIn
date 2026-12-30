using System.Text;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;

namespace MerlAIn.Api.Books;

/// <summary>
/// Reads the selectable text of a page as Markdown: columns in reading order, headings from the
/// PDF bookmarks, and from the font size where the bookmarks do not go down to level 3.
/// </summary>
public static class TextLayer
{
    private sealed record Line(int Block, string Text, double Size);

    private sealed record Match(int First, int Last, int RunInWords, double Size);

    public static string Read(Page page, PdfOutline? outline = null)
    {
        outline ??= PdfOutline.Empty;
        var words = page.GetWords(NearestNeighbourWordExtractor.Instance).Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
        if (words.Count == 0)
        {
            return "";
        }

        var sizes = page.Letters.Select(l => l.PointSize).Order().ToList();
        var bodySize = sizes[sizes.Count / 2];
        var lines = UnsupervisedReadingOrderDetector.Instance.Get(DocstrumBoundingBoxes.Instance.GetBlocks(words))
            .SelectMany((block, index) => block.TextLines.Select(l => new Line(
                index, l.Text.Trim(), l.Words.SelectMany(w => w.Letters).Average(letter => letter.PointSize))))
            .Where(l => l.Text.Length > 0)
            .ToList();

        var headings = outline.ForPage(page.Number).ToList();
        var matches = new Match?[headings.Count];
        var used = new bool[lines.Count];
        for (var h = 0; h < headings.Count; h++)
        {
            if (Find(lines, used, headings[h].Title, bodySize) is { } match)
            {
                matches[h] = match;
                Array.Fill(used, true, match.First, match.Last - match.First + 1);
            }
        }

        var output = new List<(int Level, string Text)>();
        var paragraph = new List<Line>();

        void Flush()
        {
            var text = HeadingLevels.JoinLines(paragraph.Select(l => l.Text));
            if (text.Length == 0)
            {
                paragraph.Clear();
                return;
            }

            var level = paragraph.Count <= 2 && text.Length <= 120 && outline.Depth < 3
                ? HeadingLevels.FromSize(paragraph.Average(l => l.Size), bodySize)
                : 0;
            paragraph.Clear();
            if (level == 0)
            {
                output.Add((0, text));
                return;
            }

            level = Math.Max(level, outline.Depth + 1);
            // A title set on several lines comes out as several blocks of the same size.
            if (output.Count > 0 && output[^1].Level == level && headings.Count == 0)
            {
                output[^1] = (level, $"{output[^1].Text} {text}");
            }
            else
            {
                output.Add((level, text));
            }
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var h = Array.FindIndex(matches, m => m?.First == i);
            if (h >= 0)
            {
                Flush();
                var match = matches[h]!;
                output.Add((headings[h].Level, headings[h].Title));
                if (match.RunInWords > 0)
                {
                    var rest = lines[i].Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(match.RunInWords);
                    paragraph.Add(lines[i] with { Text = string.Join(' ', rest) });
                }

                i = match.Last;
                continue;
            }

            if (paragraph.Count > 0 && lines[i].Block != paragraph[^1].Block)
            {
                Flush();
            }

            paragraph.Add(lines[i]);
        }

        Flush();

        // A chapter or section title drawn as artwork still applies: keep it in outline order.
        var at = 0;
        for (var h = 0; h < headings.Count; h++)
        {
            var found = output.IndexOf((headings[h].Level, headings[h].Title));
            if (found >= 0)
            {
                at = found + 1;
            }
            else if (headings[h].Level < 3)
            {
                output.Insert(at++, (headings[h].Level, headings[h].Title));
            }
        }

        var result = new StringBuilder();
        foreach (var (level, text) in output)
        {
            if (level > 0)
            {
                result.Append('#', level).Append(' ');
            }

            result.Append(text).Append("\n\n");
        }

        return result.ToString().Trim();
    }

    /// <summary>
    /// Finds the lines that print a bookmark title: one or more whole lines, or the capitalised
    /// words that open a paragraph. The title must stand out from the body text.
    /// </summary>
    private static Match? Find(List<Line> lines, bool[] used, string title, double bodySize)
    {
        var targets = new[] { Normalize(title), Normalize(title[(title.IndexOf(':') + 1)..]) }.Where(t => t.Length > 0).ToArray();
        var found = new List<Match>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (used[i])
            {
                continue;
            }

            var text = "";
            for (var j = i; j < lines.Count && !used[j]; j++)
            {
                text += Normalize(lines[j].Text);
                if (targets.Contains(text))
                {
                    var size = lines.Skip(i).Take(j - i + 1).Average(l => l.Size);
                    if (StandsOut(string.Concat(lines.Skip(i).Take(j - i + 1).Select(l => l.Text)), size, bodySize))
                    {
                        found.Add(new Match(i, j, 0, size));
                    }

                    break;
                }

                if (!targets.Any(t => t.StartsWith(text, StringComparison.Ordinal)))
                {
                    break;
                }
            }

            var words = lines[i].Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (var count = 1; count < words.Length; count++)
            {
                var opening = string.Concat(words.Take(count));
                if (targets.Contains(Normalize(opening)) && !opening.Any(char.IsLower) && lines[i].Size >= bodySize * 0.85)
                {
                    found.Add(new Match(i, i, count, lines[i].Size));
                    break;
                }
            }
        }

        return found.OrderByDescending(m => m.Size).FirstOrDefault();
    }

    // Running heads repeat titles in a smaller size.
    private static bool StandsOut(string text, double size, double bodySize) =>
        size >= bodySize * 1.15 || (size >= bodySize * 0.85 && !text.Any(char.IsLower));

    private static string Normalize(string text) =>
        string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();
}
