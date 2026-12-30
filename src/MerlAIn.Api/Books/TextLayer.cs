using System.Text;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;

namespace MerlAIn.Api.Books;

/// <summary>Reads the selectable text of a page as Markdown: columns in reading order, large text as headings.</summary>
public static class TextLayer
{
    public static string Read(Page page)
    {
        var words = page.GetWords(NearestNeighbourWordExtractor.Instance).Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
        if (words.Count == 0)
        {
            return "";
        }

        var sizes = page.Letters.Select(l => l.PointSize).Order().ToList();
        var bodySize = sizes[sizes.Count / 2];
        var blocks = DocstrumBoundingBoxes.Instance.GetBlocks(words);
        var result = new StringBuilder();
        foreach (var block in UnsupervisedReadingOrderDetector.Instance.Get(blocks))
        {
            var text = Join(block);
            if (text.Length == 0)
            {
                continue;
            }

            var size = block.TextLines.SelectMany(l => l.Words).SelectMany(w => w.Letters).Average(l => l.PointSize);
            var heading = block.TextLines.Count <= 2 && text.Length <= 120 && size >= bodySize * 1.2;
            result.Append(heading ? "## " : "").Append(text).Append("\n\n");
        }

        return result.ToString().Trim();
    }

    private static string Join(TextBlock block)
    {
        var text = new StringBuilder();
        foreach (var line in block.TextLines.Select(l => l.Text.Trim()).Where(l => l.Length > 0))
        {
            // Re-join a word hyphenated across two lines.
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
