using UglyToad.PdfPig.Content;

namespace MerlAIn.Api.Books;

/// <summary>
/// One page to extract. <see cref="SinglePagePdf"/> builds a one-page PDF on demand;
/// <see cref="OcrUsed"/> is called when the returned text comes from OCR.
/// </summary>
public sealed record PageInput(int PageNumber, Page Page, Func<byte[]> SinglePagePdf, PdfOutline? Outline = null, Action? OcrUsed = null);

/// <summary>Turns one PDF page into Markdown or plain text.</summary>
public interface IPageTextExtractor
{
    Task<string> ExtractAsync(PageInput page, bool forceOcr, CancellationToken ct = default);
}

/// <summary>Uses the selectable text, and OCR only for scanned pages or when forced.</summary>
public sealed class PdfPageExtractor(IOcrEngine ocr) : IPageTextExtractor
{
    // A scanned page can still carry a page number or a watermark as selectable text.
    private const int ScannedTextThreshold = 20;

    // Born-digital books often put a page-sized background image under real text: that text is
    // the better source, so a page-sized image only marks a scan when the text is incidental.
    private const int SubstantiveTextThreshold = 100;

    public async Task<string> ExtractAsync(PageInput page, bool forceOcr, CancellationToken ct = default)
    {
        var text = TextLayer.Read(page.Page, page.Outline);
        var images = page.Page.GetImages().ToArray();
        var pageArea = page.Page.Width * page.Page.Height;
        var hasPageSizedImage = images.Any(image =>
            image.BoundingBox.Width * image.BoundingBox.Height >= pageArea * 0.6);
        var scanned = images.Length > 0
            && (text.Length < ScannedTextThreshold || (hasPageSizedImage && text.Length < SubstantiveTextThreshold));
        if (!forceOcr && !scanned)
        {
            return text;
        }

        var recognized = await ocr.ReadAsync(page.SinglePagePdf(), ct);
        if (!forceOcr && string.IsNullOrWhiteSpace(recognized))
        {
            return text;
        }

        page.OcrUsed?.Invoke();
        return recognized;
    }
}
