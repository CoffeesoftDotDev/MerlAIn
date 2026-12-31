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
    TimeProvider clock,
    ILogger<BookImporter> logger)
{
    private int _ocrPages;
    private bool _indexErrorLogged;

    public static string FileKey(Guid bookId) => $"books/{bookId}.pdf";

    /// <summary>Adds an import log entry; it is saved with the next database write.</summary>
    public void Log(Guid bookId, ImportLogLevel level, string message, int? page = null) =>
        db.ImportLogs.Add(new ImportLog
        {
            BookId = bookId,
            At = clock.GetUtcNow().UtcDateTime,
            Level = level,
            PageNumber = page,
            Message = message,
        });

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
            var outline = PdfOutline.Read(document);

            var saved = await db.BookPages.Where(p => p.BookId == bookId).ToDictionaryAsync(p => p.PageNumber, ct);
            var done = saved.Values.Count(p => !p.Outdated);
            Log(book.Id, ImportLogLevel.Info, done == 0
                ? $"Import démarré : {book.PageCount} page(s) à traiter{(book.ForceOcr ? " avec OCR forcé" : "")}."
                : $"Reprise de l'import : {book.PageCount - done} page(s) à traiter, {done} déjà lue(s).");
            await db.SaveChangesAsync(ct);

            var headings = HeadingPath.Empty;
            for (var number = 1; number <= book.PageCount; number++)
            {
                if (saved.TryGetValue(number, out var existing) && !existing.Outdated)
                {
                    // Indexed by the final pass; here only its headings carry over to the following pages.
                    PageChunker.Split(existing.Text, ref headings);
                    continue;
                }

                var page = await ExtractPageAsync(book, document, outline, number, ct);
                if (existing is null)
                {
                    db.BookPages.Add(page);
                }
                else
                {
                    page = Reread(book, existing, page);
                }

                book.ProcessedPages = ++done;
                await db.SaveChangesAsync(ct);

                var sections = Sections(book.Id, page, ref headings);
                if (!page.Failed)
                {
                    await IndexAsync(book, sections, ct);
                }
            }

            await CompleteAsync(book, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // Stays "Processing" and resumes at the next start.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Import of book {BookId} stopped.", bookId);
            Log(book.Id, ImportLogLevel.Error, $"Import interrompu : {ex.Message}");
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
        var count = await RebuildIndexAsync(book, ct);
        if (book.IndexError is null)
        {
            Log(book.Id, ImportLogLevel.Info, $"Réindexation terminée : {count} passage(s).");
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Makes the index match the saved pages; on failure the previous passages stay searchable.</summary>
    private async Task<int> RebuildIndexAsync(Book book, CancellationToken ct)
    {
        var pages = await db.BookPages.Where(p => p.BookId == book.Id && !p.Failed).OrderBy(p => p.PageNumber).ToListAsync(ct);
        var headings = HeadingPath.Empty;
        var sections = new List<SearchSection>();
        foreach (var page in pages)
        {
            sections.AddRange(Sections(book.Id, page, ref headings));
        }

        try
        {
            await search.ReplaceBookAsync(book.Id, sections, ct);
            book.IndexError = null;
        }
        catch (SearchUnavailableException ex)
        {
            book.IndexError = ex.Message;
            Log(book.Id, ImportLogLevel.Warning, $"Indexation de recherche impossible : {ex.Message}");
        }

        return sections.Count;
    }

    /// <summary>Applies a forced new read to a saved page, keeping its text when the new read brings none.</summary>
    private BookPage Reread(Book book, BookPage saved, BookPage read)
    {
        saved.Outdated = false;
        if (!saved.Failed && !string.IsNullOrWhiteSpace(saved.Text) && string.IsNullOrWhiteSpace(read.Text))
        {
            Log(book.Id, ImportLogLevel.Warning, "Nouvelle lecture sans résultat : texte précédent conservé.", saved.PageNumber);
            return saved;
        }

        saved.Text = read.Text;
        saved.Failed = read.Failed;
        saved.Error = read.Error;
        return saved;
    }

    /// <summary>The passages of one page; <paramref name="headings"/> carries the current titles from page to page.</summary>
    public static IReadOnlyList<SearchSection> Sections(Guid bookId, BookPage page, ref HeadingPath headings) =>
        [.. PageChunker.Split(page.Text, ref headings).Select((chunk, index) =>
            new SearchSection($"{bookId:N}-{page.PageNumber}-{index}", bookId, page.PageNumber, chunk.Heading, chunk.Text)
            {
                H1 = chunk.H1,
                H2 = chunk.H2,
                H3 = chunk.H3,
            })];

    private async Task<BookPage> ExtractPageAsync(
        Book book, UglyToad.PdfPig.PdfDocument document, PdfOutline outline, int number, CancellationToken ct)
    {
        try
        {
            var usedOcr = false;
            var input = new PageInput(number, document.GetPage(number), () => PdfFiles.SinglePage(document, number), outline, () => usedOcr = true);
            var text = await extractor.ExtractAsync(input, book.ForceOcr, ct);
            if (usedOcr)
            {
                _ocrPages++;
                Log(book.Id, ImportLogLevel.Info, "Page lue par OCR.", number);
            }

            return new BookPage { BookId = book.Id, PageNumber = number, Text = text };
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            logger.LogWarning(ex, "Page {Page} of book {BookId} failed.", number, book.Id);
            Log(book.Id, ImportLogLevel.Error, ex.Message, number);
            return new BookPage { BookId = book.Id, PageNumber = number, Failed = true, Error = ex.Message };
        }
    }

    private async Task IndexAsync(Book book, IReadOnlyList<SearchSection> sections, CancellationToken ct)
    {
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
            if (!_indexErrorLogged)
            {
                // One entry is enough: every following page would repeat it.
                _indexErrorLogged = true;
                Log(book.Id, ImportLogLevel.Warning, $"Indexation de recherche impossible : {ex.Message}", sections[0].Page);
            }

            await db.SaveChangesAsync(ct);
        }
    }

    private async Task CompleteAsync(Book book, CancellationToken ct)
    {
        // Covers pages saved just before a stop and passages left by an earlier read.
        await RebuildIndexAsync(book, ct);

        var pages = await db.BookPages.Where(p => p.BookId == book.Id)
            .Select(p => new { p.PageNumber, p.Failed, p.Error, HasText = p.Text != "" })
            .ToListAsync(ct);
        var failed = pages.Where(p => p.Failed).Select(p => p.PageNumber).Order().ToList();

        if (failed.Count == pages.Count)
        {
            book.Status = BookStatus.Failed;
            book.Error = $"Aucune page n'a pu être lue. {pages.FirstOrDefault(p => p.Failed)?.Error}".TrimEnd();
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

        var summary = $"Import terminé : {pages.Count - failed.Count} page(s) lue(s) dont {_ocrPages} par OCR cette fois-ci, {failed.Count} en échec.";
        Log(book.Id, book.Status == BookStatus.Ready ? ImportLogLevel.Info : ImportLogLevel.Warning,
            book.Error is null ? summary : $"{summary} {book.Error}");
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
