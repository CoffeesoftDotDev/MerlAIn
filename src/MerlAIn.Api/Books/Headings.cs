using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Outline;

namespace MerlAIn.Api.Books;

/// <summary>Heading levels shared by the text layer and OCR: chapter (1), section (2), subsection (3).</summary>
public static class HeadingLevels
{
    /// <summary>The level suggested by a font size relative to the body text; 0 for body text.</summary>
    public static int FromSize(double size, double bodySize) => (size / bodySize) switch
    {
        >= 1.8 => 1,
        >= 1.45 => 2,
        >= 1.2 => 3,
        _ => 0,
    };

    /// <summary>Joins the lines of a paragraph, re-joining words hyphenated across two lines.</summary>
    public static string JoinLines(IEnumerable<string> lines)
    {
        var text = new StringBuilder();
        foreach (var line in lines.Select(l => l.Trim()).Where(l => l.Length > 0))
        {
            if (text.Length > 1 && text[^1] == '-' && char.IsLetter(text[^2]) && char.IsLower(line[0]))
            {
                text.Length--;
            }
            else if (text.Length > 0)
            {
                text.Append(' ');
            }

            text.Append(line);
        }

        return text.ToString();
    }
}

/// <summary>One bookmark of the PDF outline, at level 1 to 3.</summary>
public sealed record OutlineHeading(int Page, int Level, string Title);

/// <summary>The PDF bookmarks, the most reliable source of chapter and section titles.</summary>
public sealed partial class PdfOutline(IEnumerable<OutlineHeading> headings)
{
    public static readonly PdfOutline Empty = new([]);

    private readonly ILookup<int, OutlineHeading> _byPage = headings.ToLookup(h => h.Page);

    /// <summary>Deepest level used by the outline; 0 without bookmarks.</summary>
    public int Depth { get; } = headings.Select(h => h.Level).DefaultIfEmpty(0).Max();

    public IEnumerable<OutlineHeading> ForPage(int page) => _byPage[page];

    public static PdfOutline Read(PdfDocument document)
    {
        if (!document.TryGetBookmarks(out var bookmarks))
        {
            return Empty;
        }

        return new PdfOutline(bookmarks.GetNodes()
            .OfType<DocumentBookmarkNode>()
            // Deeper levels stay inside their subsection; sidebars and tables are not sections.
            .Where(n => n.Level < 3 && !SidebarTitle().IsMatch(n.Title))
            .Select(n => new OutlineHeading(n.PageNumber, n.Level + 1, n.Title.Trim()))
            .Where(h => h.Title.Length > 0));
    }

    [GeneratedRegex(@"^\s*(text ?box|table|encadré|tableau)\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex SidebarTitle();
}
