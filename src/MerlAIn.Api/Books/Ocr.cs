using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Extensions.Options;
using PDFtoImage;

namespace MerlAIn.Api.Books;

/// <summary>Reads the text of a page rendered as an image.</summary>
public interface IOcrEngine
{
    bool IsAvailable { get; }

    Task<string> ReadAsync(byte[] singlePagePdf, CancellationToken ct = default);
}

/// <summary>
/// Turns Tesseract's TSV output into Markdown: a scan has no font sizes, so a short paragraph
/// set in taller lines than the body is a heading (levels 1 to 3).
/// </summary>
public static class TesseractTsv
{
    private sealed class Line(string block, string paragraph, double height)
    {
        public string Block { get; } = block;
        public string Paragraph { get; } = paragraph;
        public double Height { get; } = height;
        public List<string> Words { get; } = [];
    }

    public static string ToMarkdown(string tsv)
    {
        var lines = new List<Line>();
        foreach (var row in tsv.Split('\n'))
        {
            // level, page, block, paragraph, line, word, left, top, width, height, confidence, text
            var cells = row.TrimEnd('\r').Split('\t');
            if (cells.Length < 12 || !int.TryParse(cells[0], out var level))
            {
                continue;
            }

            if (level == 4)
            {
                lines.Add(new Line(cells[2], cells[3], double.Parse(cells[9], CultureInfo.InvariantCulture)));
            }
            else if (level == 5 && lines.Count > 0 && !string.IsNullOrWhiteSpace(cells[11]))
            {
                lines[^1].Words.Add(cells[11].Trim());
            }
        }

        lines.RemoveAll(l => l.Words.Count == 0);
        if (lines.Count == 0)
        {
            return "";
        }

        // The median height per word is that of the body text.
        var heights = lines.SelectMany(l => Enumerable.Repeat(l.Height, l.Words.Count)).Order().ToList();
        var bodyHeight = heights[heights.Count / 2];

        var result = new StringBuilder();
        foreach (var paragraph in lines.GroupBy(l => (l.Block, l.Paragraph)))
        {
            var text = HeadingLevels.JoinLines(paragraph.Select(l => string.Join(' ', l.Words)));
            var level = paragraph.Count() <= 2 && text.Length <= 120
                ? HeadingLevels.FromSize(paragraph.Average(l => l.Height), bodyHeight)
                : 0;
            if (level > 0)
            {
                result.Append('#', level).Append(' ');
            }

            result.Append(text).Append("\n\n");
        }

        return result.ToString().Trim();
    }
}

/// <summary>Local OCR: PDFium renders the page, the Tesseract command line reads it.</summary>
[SupportedOSPlatform("windows")]
[SupportedOSPlatform("linux")]
[SupportedOSPlatform("macos")]
public sealed class TesseractOcrEngine(IOptions<ImportOptions> options) : IOcrEngine
{
    private bool? _available;

    private ImportOptions Options => options.Value;

    public bool IsAvailable => _available ??= Probe(Options.TesseractPath);

    public async Task<string> ReadAsync(byte[] singlePagePdf, CancellationToken ct = default)
    {
        var image = Path.Combine(Path.GetTempPath(), $"merlain-ocr-{Guid.NewGuid():N}.png");
        try
        {
            Conversion.SavePng(image, singlePagePdf, page: 0, options: new RenderOptions(Dpi: Options.OcrDpi));
            return await RecognizeAsync(image, ct);
        }
        finally
        {
            File.Delete(image);
        }
    }

    private async Task<string> RecognizeAsync(string image, CancellationToken ct)
    {
        using var process = Start(Options.TesseractPath, image, "stdout", "-l", Options.OcrLanguages, "--psm", "3", "tsv")
            ?? throw new InvalidOperationException("OCR nécessaire : Tesseract n'est pas installé (Import__TesseractPath).");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(Options.PageTimeoutSeconds));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return process.ExitCode == 0
                ? TesseractTsv.ToMarkdown(await output)
                : throw new InvalidOperationException($"Tesseract a échoué : {(await errors).Trim().Split('\n')[0]}");
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            ct.ThrowIfCancellationRequested();
            throw new InvalidOperationException("L'OCR de la page a dépassé le délai.");
        }
    }

    private static bool Probe(string path)
    {
        using var process = Start(path, "--version");
        if (process is null)
        {
            return false;
        }

        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0;
    }

    private static Process? Start(string path, params string[] arguments)
    {
        var start = new ProcessStartInfo(path)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        try
        {
            return Process.Start(start);
        }
        catch (Win32Exception)
        {
            return null;
        }
    }
}
