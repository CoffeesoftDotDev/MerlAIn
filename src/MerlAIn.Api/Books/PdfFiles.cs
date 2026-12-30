using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Writer;

namespace MerlAIn.Api.Books;

/// <summary>A file that cannot be imported; the message tells the user why.</summary>
public sealed class PdfRejectedException(string message) : Exception(message);

public sealed record PdfInfo(int PageCount, string? Title, string SampleText);

/// <summary>Reads PDF facts and splits single pages (PdfPig).</summary>
public static class PdfFiles
{
    public static PdfInfo Inspect(string path)
    {
        if (!HasPdfHeader(path))
        {
            throw new PdfRejectedException("Le fichier n'est pas un PDF lisible.");
        }

        try
        {
            using var document = Open(path);
            if (document.NumberOfPages == 0)
            {
                throw new PdfRejectedException("Le PDF ne contient aucune page.");
            }

            var sample = new StringBuilder();
            foreach (var number in Enumerable.Range(1, Math.Min(document.NumberOfPages, 8)))
            {
                try
                {
                    sample.Append(document.GetPage(number).Text).Append(' ');
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // A broken sample page only weakens the language guess; the import reports it later.
                }
            }

            var title = document.Information.Title;
            return new PdfInfo(document.NumberOfPages, string.IsNullOrWhiteSpace(title) ? null : title.Trim(), sample.ToString());
        }
        catch (PdfRejectedException)
        {
            throw;
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new PdfRejectedException("Le PDF est protégé par un mot de passe.");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new PdfRejectedException("Le PDF est illisible ou endommagé.");
        }
    }

    public static PdfDocument Open(string path) => PdfDocument.Open(path, new ParsingOptions { UseLenientParsing = true });

    public static byte[] SinglePage(PdfDocument source, int pageNumber)
    {
        using var builder = new PdfDocumentBuilder();
        builder.AddPage(source, pageNumber);
        return builder.Build();
    }

    private static bool HasPdfHeader(string path)
    {
        Span<byte> header = stackalloc byte[1024];
        using var stream = File.OpenRead(path);
        var read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        return header[..read].IndexOf("%PDF-"u8) >= 0;
    }
}
