using System.Text;
using System.Text.RegularExpressions;

namespace MerlAIn.Api.Books;

/// <summary>The titles a passage falls under; an empty string means no title at that level.</summary>
public sealed record HeadingPath(string H1, string H2, string H3)
{
    public static HeadingPath Empty { get; } = new("", "", "");

    public string Deepest => H3.Length > 0 ? H3 : H2.Length > 0 ? H2 : H1;

    /// <summary>A new title replaces its level and clears the deeper ones.</summary>
    public HeadingPath With(int level, string title) => level switch
    {
        1 => new(title, "", ""),
        2 => new(H1, title, ""),
        _ => new(H1, H2, title),
    };
}

public sealed record Chunk(string H1, string H2, string H3, string Text)
{
    public string Heading => new HeadingPath(H1, H2, H3).Deepest;
}

/// <summary>Splits a page's Markdown into passages small enough to quote, one per heading down to level 3.</summary>
public static partial class PageChunker
{
    public static IReadOnlyList<Chunk> Split(string markdown, int maxChars = 900)
    {
        var path = HeadingPath.Empty;
        return Split(markdown, ref path, maxChars);
    }

    /// <param name="path">The titles in force at the top of the page; updated to those at its end.</param>
    public static IReadOnlyList<Chunk> Split(string markdown, ref HeadingPath path, int maxChars = 900)
    {
        var chunks = new List<Chunk>();
        var current = path;
        var hasHeading = false;
        var buffer = new StringBuilder();

        void Flush()
        {
            var text = buffer.ToString().Trim();
            if (text.Length > 0)
            {
                chunks.Add(new Chunk(current.H1, current.H2, current.H3, text));
            }

            buffer.Clear();
        }

        var cleaned = ImagePlaceholder().Replace(markdown.Replace("\r\n", "\n"), "");
        foreach (var block in BlankLines().Split(cleaned))
        {
            var lines = block.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
            while (lines.Count > 0 && Heading().Match(lines[0]) is { Success: true } heading)
            {
                Flush();
                current = current.With(heading.Groups[1].Length, heading.Groups[2].Value.Trim());
                hasHeading = true;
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
        if (chunks.Count == 0 && hasHeading && current.Deepest.Length > 0)
        {
            chunks.Add(new Chunk(current.H1, current.H2, current.H3, current.Deepest));
        }

        path = current;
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

    [GeneratedRegex(@"^(#{1,3})\s+(.*)$")]
    private static partial Regex Heading();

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
