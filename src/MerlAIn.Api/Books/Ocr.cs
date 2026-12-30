using System.ComponentModel;
using System.Diagnostics;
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
        using var process = Start(Options.TesseractPath, image, "stdout", "-l", Options.OcrLanguages, "--psm", "3")
            ?? throw new InvalidOperationException("OCR nécessaire : Tesseract n'est pas installé (Import__TesseractPath).");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(Options.PageTimeoutSeconds));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return process.ExitCode == 0
                ? (await output).Trim()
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
