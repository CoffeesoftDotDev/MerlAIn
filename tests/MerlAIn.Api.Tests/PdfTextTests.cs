using System.Diagnostics;
using MerlAIn.Api.Books;
using Microsoft.Extensions.Options;
using PDFtoImage;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace MerlAIn.Api.Tests;

public class PdfTextTests
{
    [Fact]
    public void Columns_are_read_one_after_the_other_and_large_text_becomes_a_heading()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        page.AddText("Combat", 22, new PdfPoint(50, 780), font);
        string[] left = ["Left column first line about swords", "and shields used by every fighter", "during a long campaign of war."];
        string[] right = ["Right column talks about magic", "and the spells cast by mages", "who study in the ancient tower."];
        for (var i = 0; i < left.Length; i++)
        {
            page.AddText(left[i], 10, new PdfPoint(50, 740 - (i * 13)), font);
            page.AddText(right[i], 10, new PdfPoint(330, 740 - (i * 13)), font);
        }

        using var document = PdfDocument.Open(builder.Build());
        var text = TextLayer.Read(document.GetPage(1));

        Assert.StartsWith("## Combat", text);
        Assert.Contains("swords and shields used by every fighter during", text);
        Assert.True(text.IndexOf("war.", StringComparison.Ordinal) < text.IndexOf("Right column", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Page_sized_scan_prefers_short_ocr_and_preserves_selectable_text_fallbacks()
    {
        var png = RenderPng("A synthetic page rendered to create a scanned image.", dpi: 120);
        var builder = new PdfDocumentBuilder();
        var scannedPage = builder.AddPage(PageSize.A4);
        scannedPage.AddPng(png, new PdfRectangle(0, 0, 595, 842));
        scannedPage.AddText("Copyright 2026 - incidental selectable watermark", 10, new PdfPoint(40, 30),
            builder.AddStandard14Font(Standard14Font.Helvetica));
        var textPage = builder.AddPage(PageSize.A4);
        textPage.AddPng(png, new PdfRectangle(50, 50, 150, 150));
        textPage.AddText("Selectable rule text with enough words to preserve without OCR.", 10, new PdfPoint(50, 780),
            builder.AddStandard14Font(Standard14Font.Helvetica));
        using var document = PdfDocument.Open(builder.Build());
        var ocr = new StubOcrEngine("Short scanned OCR.");
        var extractor = new PdfPageExtractor(ocr);

        var scannedText = await extractor.ExtractAsync(
            new PageInput(1, document.GetPage(1), () => PdfFiles.SinglePage(document, 1)),
            forceOcr: false);
        var selectableText = await extractor.ExtractAsync(
            new PageInput(2, document.GetPage(2), () => PdfFiles.SinglePage(document, 2)),
            forceOcr: false);
        var emptyOcr = new StubOcrEngine(string.Empty);
        var fallbackText = await new PdfPageExtractor(emptyOcr).ExtractAsync(
            new PageInput(1, document.GetPage(1), () => PdfFiles.SinglePage(document, 1)),
            forceOcr: false);
        var forcedOcr = new StubOcrEngine("Forced OCR.");
        var forcedText = await new PdfPageExtractor(forcedOcr).ExtractAsync(
            new PageInput(2, document.GetPage(2), () => PdfFiles.SinglePage(document, 2)),
            forceOcr: true);

        Assert.Equal("Short scanned OCR.", scannedText);
        Assert.Contains("Selectable rule text", selectableText);
        Assert.Equal(1, ocr.Calls);
        Assert.Contains("Copyright 2026", fallbackText);
        Assert.Equal(1, emptyOcr.Calls);
        Assert.Equal("Forced OCR.", forcedText);
        Assert.Equal(1, forcedOcr.Calls);
    }

    [Fact]
    public async Task A_page_with_a_page_sized_background_and_real_text_is_not_sent_to_ocr()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PageSize.A4);
        page.AddPng(RenderPng("Parchment background.", dpi: 72), new PdfRectangle(0, 0, 595, 842));
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        string[] lines =
        [
            "A Player-hero who takes an action describes what they do and how they intend to do it,",
            "and the Lore master then decides whether the attempt calls for a roll of the dice.",
        ];
        for (var i = 0; i < lines.Length; i++)
        {
            page.AddText(lines[i], 10, new PdfPoint(50, 780 - (i * 13)), font);
        }

        using var document = PdfDocument.Open(builder.Build());
        var ocr = new StubOcrEngine("Should not be used.");

        var text = await new PdfPageExtractor(ocr).ExtractAsync(
            new PageInput(1, document.GetPage(1), () => PdfFiles.SinglePage(document, 1)),
            forceOcr: false);

        Assert.Contains("Lore master", text);
        Assert.Equal(0, ocr.Calls);
    }

    [TesseractFact]
    public async Task A_scanned_page_is_read_by_tesseract()
    {
        // Render a text page, then embed only the picture: a synthetic scanned page.
        var png = RenderPng("The sneak attack deals two extra dice.\nA wizard needs a full rest to recover.", dpi: 200);
        var builder = new PdfDocumentBuilder();
        builder.AddPage(PageSize.A4).AddPng(png, new PdfRectangle(0, 0, 595, 842));
        using var scanned = PdfDocument.Open(builder.Build());

#pragma warning disable CA1416
        var extractor = new PdfPageExtractor(new TesseractOcrEngine(Options.Create(new ImportOptions { OcrLanguages = "eng" })));
#pragma warning restore CA1416
        var page = scanned.GetPage(1);
        var text = await extractor.ExtractAsync(new PageInput(1, page, () => PdfFiles.SinglePage(scanned, 1)), forceOcr: false);

        Assert.Contains("sneak attack", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("full rest", text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Renders a text page to a PNG, the picture a scanned or background page embeds.</summary>
    private static byte[] RenderPng(string text, int dpi)
    {
        using var png = new MemoryStream();
#pragma warning disable CA1416
        Conversion.SavePng(png, Pdfs.Make(text), page: 0, options: new RenderOptions(Dpi: dpi));
#pragma warning restore CA1416
        return png.ToArray();
    }

    /// <summary>Skipped where Tesseract is not installed.</summary>
    private sealed class TesseractFactAttribute : FactAttribute
    {
        public TesseractFactAttribute()
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo("tesseract", "--version") { RedirectStandardOutput = true, RedirectStandardError = true });
                process!.WaitForExit();
            }
            catch (System.ComponentModel.Win32Exception)
            {
                Skip = "Tesseract is not installed.";
            }
        }
    }

    private sealed class StubOcrEngine(string result) : IOcrEngine
    {
        public bool IsAvailable => true;

        public int Calls { get; private set; }

        public Task<string> ReadAsync(byte[] singlePagePdf, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }
}
