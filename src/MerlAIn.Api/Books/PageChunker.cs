using System.Text;
using System.Text.RegularExpressions;

namespace MerlAIn.Api.Books;

public sealed record Chunk(string Heading, string Text);

/// <summary>Splits a page's Markdown into passages small enough to quote, keeping their heading.</summary>
public static partial class PageChunker
{
    public static IReadOnlyList<Chunk> Split(string markdown, int maxChars = 900)
    {
        var chunks = new List<Chunk>();
        var heading = "";
        var buffer = new StringBuilder();

        void Flush()
        {
            var text = buffer.ToString().Trim();
            if (text.Length > 0)
            {
                chunks.Add(new Chunk(heading, text));
            }

            buffer.Clear();
        }

        var cleaned = ImagePlaceholder().Replace(markdown.Replace("\r\n", "\n"), "");
        foreach (var block in BlankLines().Split(cleaned))
        {
            var lines = block.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
            while (lines.Count > 0 && lines[0].StartsWith('#'))
            {
                Flush();
                heading = lines[0].TrimStart('#').Trim();
                lines.RemoveAt(0);
            }

            var paragraph = string.Join('\n', lines).Trim();
            if (paragraph.Length == 0)
            {
                continue;
            }

            if (buffer.Length > 0 && buffer.Length + paragraph.Length + 2 > maxChars)
            {
                Flush();
            }

            foreach (var piece in SplitLong(paragraph, maxChars))
            {
                if (buffer.Length > 0 && buffer.Length + piece.Length + 2 > maxChars)
                {
                    Flush();
                }

                if (buffer.Length > 0)
                {
                    buffer.Append("\n\n");
                }

                buffer.Append(piece);
            }
        }

        Flush();
        // A heading alone (no body) is still searchable.
        if (chunks.Count == 0 && heading.Length > 0)
        {
            chunks.Add(new Chunk(heading, heading));
        }

        return chunks;
    }

    private static IEnumerable<string> SplitLong(string paragraph, int maxChars)
    {
        while (paragraph.Length > maxChars)
        {
            var cut = paragraph.LastIndexOfAny(['.', '!', '?', '\n'], maxChars - 1);
            if (cut < maxChars / 2)
            {
                cut = paragraph.LastIndexOf(' ', maxChars - 1);
            }

            if (cut <= 0)
            {
                cut = maxChars - 1;
            }

            yield return paragraph[..(cut + 1)].Trim();
            paragraph = paragraph[(cut + 1)..].Trim();
        }

        if (paragraph.Length > 0)
        {
            yield return paragraph;
        }
    }

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex BlankLines();

    [GeneratedRegex(@"<!--\s*image\s*-->")]
    private static partial Regex ImagePlaceholder();
}

/// <summary>A rough French/English guess, only used to pre-fill the metadata form.</summary>
public static partial class LanguageGuess
{
    private static readonly HashSet<string> French = ["le", "la", "les", "des", "est", "une", "dans", "pour", "avec", "que", "qui", "aux", "du", "sur"];
    private static readonly HashSet<string> English = ["the", "and", "of", "to", "is", "in", "for", "with", "that", "you", "are", "on", "or", "your"];

    public static string From(string text)
    {
        var words = Word().Matches(text.ToLowerInvariant()).Select(m => m.Value).ToList();
        var fr = words.Count(French.Contains);
        var en = words.Count(English.Contains);
        if (fr + en < 3)
        {
            return "";
        }

        return fr >= en ? "fr" : "en";
    }

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
