using System.Threading.Channels;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.EntityFrameworkCore;

namespace MerlAIn.Api.Books;

/// <summary>Books waiting to be processed.</summary>
public sealed class BookImportQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>();

    public void Enqueue(Guid bookId) => _channel.Writer.TryWrite(bookId);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

/// <summary>Processes one book page by page; every saved page is a resume checkpoint.</summary>
public sealed class BookImporter(
    MerlAInDbContext db,
    IBookFileStore files,
    IPageTextExtractor extractor,
    ISectionSearch search,
    ILogger<BookImporter> logger)
{
    public static string FileKey(Guid bookId) => $"books/{bookId}.pdf";

    public async Task ProcessAsync(Guid bookId, CancellationToken ct)
    {
        var book = await db.Books.FindAsync([bookId], ct);
        if (book is null || book.Status is not (BookStatus.Queued or BookStatus.Processing))
        {
            return;
        }

        book.Status = BookStatus.Processing;
        book.Error = null;
        await db.SaveChangesAsync(ct);

        var path = Path.Combine(Path.GetTempPath(), $"merlain-import-{bookId}.pdf");
        try
        {
            await files.DownloadAsync(FileKey(bookId), path, ct);
            using var document = PdfFiles.Open(path);
            book.PageCount = document.NumberOfPages;

            var done = (await db.BookPages.Where(p => p.BookId == bookId).Select(p => p.PageNumber).ToListAsync(ct)).ToHashSet();
            for (var number = 1; number <= book.PageCount; number++)
            {
                if (done.Contains(number))
                {
                    continue;
                }

                var page = await ExtractPageAsync(book, document, number, ct);
                db.BookPages.Add(page);
                done.Add(number);
                book.ProcessedPages = done.Count;
                await db.SaveChangesAsync(ct);

                if (!page.Failed)
                {
                    await IndexAsync(book, [page], ct);
                }
            }

            await CompleteAsync(book, ct);
        }
        catch (ExtractorUnavailableException ex)
        {
            await FailAsync(book, $"{ex.Message} Relancez l'import quand il répond.", ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // Stays "Processing" and resumes at the next start.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Import of book {BookId} stopped.", bookId);
            await FailAsync(book, "L'import a échoué ; relancez-le.", ct);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Indexes (again) every successful page; used by the manual semantic reindex.</summary>
    public async Task ReindexAsync(Book book, CancellationToken ct)
    {
        var pages = await db.BookPages.Where(p => p.BookId == book.Id && !p.Failed).OrderBy(p => p.PageNumber).ToListAsync(ct);
        book.IndexError = null;
        try
        {
            await search.DeleteBookAsync(book.Id, ct);
        }
        catch (SearchUnavailableException ex)
        {
            book.IndexError = ex.Message;
            await db.SaveChangesAsync(ct);
            return;
        }

        await IndexAsync(book, pages, ct);
        await db.SaveChangesAsync(ct);
    }

    public static IReadOnlyList<SearchSection> Sections(Guid bookId, BookPage page) =>
        [.. PageChunker.Split(page.Text).Select((chunk, index) =>
            new SearchSection($"{bookId:N}-{page.PageNumber}-{index}", bookId, page.PageNumber, chunk.Heading, chunk.Text))];

    private async Task<BookPage> ExtractPageAsync(Book book, UglyToad.PdfPig.PdfDocument document, int number, CancellationToken ct)
    {
        try
        {
            var input = new PageInput(number, document.GetPage(number), () => PdfFiles.SinglePage(document, number));
            var text = await extractor.ExtractAsync(input, book.ForceOcr, ct);
            return new BookPage { BookId = book.Id, PageNumber = number, Text = text };
        }
        catch (Exception ex) when (ex is not (ExtractorUnavailableException or OperationCanceledException or OutOfMemoryException))
        {
            logger.LogWarning(ex, "Page {Page} of book {BookId} failed.", number, book.Id);
            return new BookPage { BookId = book.Id, PageNumber = number, Failed = true, Error = ex.Message };
        }
    }

    private async Task IndexAsync(Book book, IReadOnlyList<BookPage> pages, CancellationToken ct)
    {
        var sections = pages.SelectMany(p => Sections(book.Id, p)).ToList();
        if (sections.Count == 0)
        {
            return;
        }

        try
        {
            await search.IndexAsync(sections, ct);
        }
        catch (SearchUnavailableException ex)
        {
            book.IndexError = ex.Message;
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task CompleteAsync(Book book, CancellationToken ct)
    {
        var pages = await db.BookPages.Where(p => p.BookId == book.Id)
            .Select(p => new { p.PageNumber, p.Failed, HasText = p.Text != "" })
            .ToListAsync(ct);
        var failed = pages.Where(p => p.Failed).Select(p => p.PageNumber).Order().ToList();

        if (failed.Count == pages.Count)
        {
            book.Status = BookStatus.Failed;
            book.Error = "Aucune page n'a pu être lue.";
        }
        else if (failed.Count > 0)
        {
            book.Status = BookStatus.Partial;
            var shown = string.Join(", ", failed.Take(20));
            book.Error = $"{failed.Count} page(s) en échec : {shown}{(failed.Count > 20 ? "…" : "")}.";
        }
        else if (!pages.Any(p => p.HasText))
        {
            book.Status = BookStatus.Failed;
            book.Error = "Aucun texte n'a été extrait.";
        }
        else
        {
            book.Status = BookStatus.Ready;
            book.Error = null;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task FailAsync(Book book, string message, CancellationToken ct)
    {
        book.Status = BookStatus.Failed;
        book.Error = message;
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Runs imports in the background and resumes unfinished ones after a restart.</summary>
public sealed class BookImportWorker(BookImportQueue queue, IServiceScopeFactory scopes, ILogger<BookImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MerlAInDbContext>();
            var unfinished = await db.Books
                .Where(b => b.Status == BookStatus.Queued || b.Status == BookStatus.Processing)
                .OrderBy(b => b.CreatedAt)
                .Select(b => b.Id)
                .ToListAsync(stoppingToken);
            unfinished.ForEach(queue.Enqueue);
        }

        await foreach (var bookId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<BookImporter>().ProcessAsync(bookId, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Import worker error for book {BookId}.", bookId);
            }
        }
    }
}
