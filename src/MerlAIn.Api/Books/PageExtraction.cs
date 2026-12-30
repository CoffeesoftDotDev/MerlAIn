using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace MerlAIn.Api.Books;

/// <summary>The extraction service itself is unavailable; the import stops and can be resumed.</summary>
public sealed class ExtractorUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>One page to extract. <see cref="SinglePagePdf"/> builds a one-page PDF on demand.</summary>
public sealed record PageInput(int PageNumber, Page Page, Func<byte[]> SinglePagePdf);

/// <summary>Turns one PDF page into Markdown or plain text.</summary>
public interface IPageTextExtractor
{
    Task<string> ExtractAsync(PageInput page, bool forceOcr, CancellationToken ct = default);
}

/// <summary>Selectable text only (no OCR); for light setups without docling.</summary>
public sealed class TextLayerExtractor : IPageTextExtractor
{
    public Task<string> ExtractAsync(PageInput page, bool forceOcr, CancellationToken ct = default)
    {
        var text = ContentOrderTextExtractor.GetText(page.Page).Trim();
        if (forceOcr || (text.Length == 0 && page.Page.GetImages().Any()))
        {
            throw new InvalidOperationException("OCR nécessaire : le service docling n'est pas activé.");
        }

        return Task.FromResult(text);
    }
}

/// <summary>Local OCR and layout analysis with docling-serve.</summary>
public sealed class DoclingExtractor(HttpClient http, IOptions<ImportOptions> options) : IPageTextExtractor
{
    public async Task<string> ExtractAsync(PageInput page, bool forceOcr, CancellationToken ct = default)
    {
        using var content = new MultipartFormDataContent
        {
            { new ByteArrayContent(page.SinglePagePdf()) { Headers = { ContentType = new("application/pdf") } }, "files", $"page-{page.PageNumber}.pdf" },
            { new StringContent("md"), "to_formats" },
            { new StringContent("true"), "do_ocr" },
            { new StringContent(forceOcr ? "true" : "false"), "force_ocr" },
            { new StringContent("placeholder"), "image_export_mode" },
        };
        foreach (var language in options.Value.OcrLanguages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            content.Add(new StringContent(language), "ocr_lang");
        }

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsync("v1/convert/file", content, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ExtractorUnavailableException("Le service d'OCR (docling) ne répond pas.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("La conversion de la page a dépassé le délai.", ex);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout)
            {
                throw new ExtractorUnavailableException($"Le service d'OCR (docling) est indisponible ({(int)response.StatusCode}).");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Conversion refusée par docling ({(int)response.StatusCode}).");
            }

            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var status = json.RootElement.TryGetProperty("status", out var s) ? s.GetString() : null;
            var markdown = json.RootElement.TryGetProperty("document", out var document)
                && document.TryGetProperty("md_content", out var md)
                    ? md.GetString()
                    : null;
            if (status is "failure" || markdown is null)
            {
                throw new InvalidOperationException("docling n'a pas pu convertir la page.");
            }

            return markdown.Trim();
        }
    }
}
