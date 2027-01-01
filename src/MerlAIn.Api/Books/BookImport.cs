using System.Diagnostics;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Books;

/// <summary>What one call to <see cref="BookImporter.ProcessAsync"/> did.</summary>
public enum ImportOutcome
{
    /// <summary>Nothing to do: the book is gone, already finished or held by another importer.</summary>
    Skipped,

    /// <summary>The book reached a final status: Ready, Partial or Failed.</summary>
    Completed,

    /// <summary>The import stopped before its end; the book stays Processing and resumes at its next unsaved page.</summary>
    Interrupted,
}

/// <summary>
/// Processes one book page by page; every saved page is a resume checkpoint. The importer holds a lease on the book
/// while it works, so several importers can share a database without importing the same book together.
/// Use one importer for one call: it keeps the state of that call.
/// </summary>
public sealed class BookImporter(
    MerlAInDbContext db,
    IBookFileStore files,
    IPageTextExtractor extractor,
    ISectionSearch search,
    TimeProvider clock,
    IOptions<ImportOptions> options,
    ImportIdentity identity,
    IServiceScopeFactory scopes,
    ILogger<BookImporter> logger)
{
    private int _ocrPages;
    private bool _indexErrorLogged;
    private Guid _bookId;
    private string _owner = "";
    private volatile bool _leaseLost;

    public static string FileKey(Guid bookId) => $"books/{bookId}.pdf";

    /// <summary>Adds an import log entry; it is saved with the next database write.</summary>
    public void Log(Guid bookId, ImportLogLevel level, string message, int? page = null) =>
        db.ImportLogs.Add(new ImportLog
        {
            BookId = bookId,
            At = Now(),
            Level = level,
            PageNumber = page,
            Message = message,
        });

    /// <summary>
    /// Imports a book that is Queued or Processing and that nobody holds. The call stops without a trace when
    /// another importer holds the book, and gives the book back when <paramref name="ct"/> asks it to stop.
    /// </summary>
    public async Task<ImportOutcome> ProcessAsync(Guid bookId, CancellationToken ct)
    {
        _bookId = bookId;
        _owner = $"{identity.Name}/{Guid.NewGuid():N}";
        if (!await TryClaimAsync(ct))
        {
            return ImportOutcome.Skipped;
        }

        using var held = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var heartbeatStop = new CancellationTokenSource();
        var heartbeat = KeepLeaseAsync(held, heartbeatStop.Token);
        Book? book = null;
        var path = Path.Combine(Path.GetTempPath(), $"merlain-import-{bookId}.pdf");
        try
        {
            book = await db.Books.FindAsync([bookId], held.Token);
            if (book is null)
            {
                return ImportOutcome.Skipped;
            }

            await ReadBookAsync(book, path, held.Token);
            return ImportOutcome.Completed;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // A stop: the book stays "Processing" and the next importer resumes it at once.
            await heartbeatStop.CancelAsync();
            await heartbeat;
            await ReleaseAsync();
            return ImportOutcome.Interrupted;
        }
        catch (Exception ex) when (ex is LeaseLostException || (_leaseLost && ex is OperationCanceledException))
        {
            logger.LogWarning("Book {BookId} is held by another importer now; this one stops without writing.", bookId);
            return ImportOutcome.Interrupted;
        }
        catch (Exception ex) when (book is not null)
        {
            logger.LogError(ex, "Import of book {BookId} stopped.", bookId);
            Log(book.Id, ImportLogLevel.Error, $"Import interrompu : {ex.Message}");
            try
            {
                await FailAsync(book, "L'import a échoué ; relancez-le.", ct);
            }
            catch (LeaseLostException)
            {
                return ImportOutcome.Interrupted;
            }

            return ImportOutcome.Completed;
        }
        finally
        {
            await heartbeatStop.CancelAsync();
            await heartbeat;
            File.Delete(path);
        }
    }

    /// <summary>Extends the lease of a book still held by <paramref name="owner"/>; false once it is not.</summary>
    public async Task<bool> RenewLeaseAsync(Guid bookId, string owner, CancellationToken ct)
    {
        // The import loop owns this importer's context, and a context is not thread safe: renew on another one.
        await using var scope = scopes.CreateAsyncScope();
        var other = scope.ServiceProvider.GetRequiredService<MerlAInDbContext>();
        var until = Now().AddSeconds(options.Value.LeaseSeconds);
        var renewed = await other.Books
            .Where(b => b.Id == bookId && b.LeaseOwner == owner && b.Status == BookStatus.Processing)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.LeaseExpiresAt, until), ct);
        return renewed == 1;
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;

    /// <summary>Takes the book when it is unfinished and nobody holds it: it is free, or its holder let the lease expire.</summary>
    private async Task<bool> TryClaimAsync(CancellationToken ct)
    {
        var bookId = _bookId;
        var owner = _owner;
        var now = Now();
        var until = now.AddSeconds(options.Value.LeaseSeconds);
        var claimed = await db.Books
            .Where(b => b.Id == bookId
                && (b.Status == BookStatus.Queued || b.Status == BookStatus.Processing)
                && (b.LeaseOwner == null || b.LeaseExpiresAt == null || b.LeaseExpiresAt < now))
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(b => b.Status, BookStatus.Processing)
                    .SetProperty(b => b.Error, (string?)null)
                    .SetProperty(b => b.LeaseOwner, owner)
                    .SetProperty(b => b.LeaseExpiresAt, until),
                ct);
        return claimed == 1;
    }

    /// <summary>
    /// Renews the lease three times per period until stopped. The import is cancelled, and writes nothing more,
    /// when the lease is lost: a renewal finds another holder, or none succeeds before the lease would have expired.
    /// </summary>
    private async Task KeepLeaseAsync(CancellationTokenSource held, CancellationToken stop)
    {
        var lease = TimeSpan.FromSeconds(options.Value.LeaseSeconds);
        var period = lease / 3;
        var renewedAt = Stopwatch.GetTimestamp();
        try
        {
            using var timer = new PeriodicTimer(period);
            while (await timer.WaitForNextTickAsync(stop))
            {
                var attemptedAt = Stopwatch.GetTimestamp();
                try
                {
                    using var attempt = CancellationTokenSource.CreateLinkedTokenSource(stop);
                    attempt.CancelAfter(period);
                    if (await RenewLeaseAsync(_bookId, _owner, attempt.Token))
                    {
                        renewedAt = attemptedAt;
                        continue;
                    }
                }
                catch (Exception ex) when (!stop.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Could not renew the lease of book {BookId}.", _bookId);
                    if (Stopwatch.GetElapsedTime(renewedAt) < lease)
                    {
                        continue;
                    }
                }

                LoseLease(held);
                return;
            }
        }
        catch (OperationCanceledException)
        {
            // The import is over.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The lease keeper of book {BookId} failed.", _bookId);
            LoseLease(held);
        }
    }

    private void LoseLease(CancellationTokenSource held)
    {
        _leaseLost = true;
        held.Cancel();
    }

    /// <summary>
    /// Saves the pending changes only while this importer still holds the book: the lease row is touched and the
    /// changes are saved in one transaction, and nothing is saved when the touch finds another holder.
    /// </summary>
    private async Task SaveHeldAsync(CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var bookId = _bookId;
        var owner = _owner;
        var until = Now().AddSeconds(options.Value.LeaseSeconds);
        var touched = await db.Books
            .Where(b => b.Id == bookId && b.LeaseOwner == owner)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.LeaseExpiresAt, until), ct);
        if (touched == 0)
        {
            throw new LeaseLostException();
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>Gives the book back after a stop; the token of the import is cancelled by then, so none is used.</summary>
    private async Task ReleaseAsync()
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var other = scope.ServiceProvider.GetRequiredService<MerlAInDbContext>();
            var bookId = _bookId;
            var owner = _owner;
            var now = Now();
            await other.Books
                .Where(b => b.Id == bookId && b.LeaseOwner == owner)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(b => b.LeaseOwner, (string?)null).SetProperty(b => b.LeaseExpiresAt, now),
                    CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not release book {BookId}; its lease will expire.", _bookId);
        }
    }

    private async Task ReadBookAsync(Book book, string path, CancellationToken ct)
    {
        await files.DownloadAsync(FileKey(book.Id), path, ct);
        using var document = PdfFiles.Open(path);
        book.PageCount = document.NumberOfPages;
        var outline = PdfOutline.Read(document);

        var saved = await db.BookPages.Where(p => p.BookId == book.Id).ToDictionaryAsync(p => p.PageNumber, ct);
        var done = saved.Values.Count(p => !p.Outdated);
        Log(book.Id, ImportLogLevel.Info, done == 0
            ? $"Import démarré : {book.PageCount} page(s) à traiter{(book.ForceOcr ? " avec OCR forcé" : "")}."
            : $"Reprise de l'import : {book.PageCount - done} page(s) à traiter, {done} déjà lue(s).");
        await SaveHeldAsync(ct);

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
            await SaveHeldAsync(ct);

            var sections = Sections(book.Id, page, ref headings);
            if (!page.Failed)
            {
                await IndexAsync(book, sections, ct);
            }
        }

        await CompleteAsync(book, ct);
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

            await SaveHeldAsync(ct);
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
        book.LeaseOwner = null;
        book.LeaseExpiresAt = null;
        await SaveHeldAsync(ct);
    }

    private async Task FailAsync(Book book, string message, CancellationToken ct)
    {
        book.Status = BookStatus.Failed;
        book.Error = message;
        book.LeaseOwner = null;
        book.LeaseExpiresAt = null;
        await SaveHeldAsync(ct);
    }

    /// <summary>Another importer took the book: this one may no longer write to it.</summary>
    private sealed class LeaseLostException : Exception;
}
