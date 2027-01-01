using MerlAIn.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Books;

/// <summary>
/// Imports the books of the API process itself: at start it takes over the unfinished ones, then it drains the queue
/// one book at a time. It is the only importer of this mode and does not exist in the worker.
/// </summary>
public sealed class InProcessImportConsumer(
    InProcessBookImportQueue queue,
    IServiceScopeFactory scopes,
    ILogger<InProcessImportConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await TakeOverAsync(stoppingToken);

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

    /// <summary>This process owns the database: whoever held a lease before it started is gone, so no lease stands in the way.</summary>
    private async Task TakeOverAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MerlAInDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<ImportOptions>>().Value;

        var until = clock.GetUtcNow().UtcDateTime.AddSeconds(options.RequeueAfterSeconds);
        await db.Books
            .Where(b => b.Status == BookStatus.Queued || b.Status == BookStatus.Processing)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.LeaseOwner, (string?)null).SetProperty(b => b.LeaseExpiresAt, until), ct);

        var unfinished = await db.Books
            .Where(b => b.Status == BookStatus.Queued || b.Status == BookStatus.Processing)
            .OrderBy(b => b.CreatedAt)
            .Select(b => b.Id)
            .ToListAsync(ct);
        foreach (var bookId in unfinished)
        {
            await queue.TryEnqueueAsync(bookId, ct);
        }
    }
}

/// <summary>
/// Hands unfinished books back to the queue when their request was lost: nobody holds them and nobody asked for
/// them for a while. Several sweepers can run at once; one wins the book of each interval.
/// </summary>
public sealed class ImportSweeper(
    IServiceScopeFactory scopes,
    IBookImportQueue queue,
    IOptions<ImportOptions> options,
    ILogger<ImportSweeper> logger) : BackgroundService
{
    private const int BatchSize = 50;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.SweepIntervalSeconds));
        try
        {
            do
            {
                try
                {
                    await SweepOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "The import sweep failed; it runs again at the next interval.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping.
        }
    }

    /// <summary>One pass; returns how many books this sweeper handed back to the queue.</summary>
    public async Task<int> SweepOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MerlAInDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow().UtcDateTime;
        var until = now.AddSeconds(options.Value.RequeueAfterSeconds);

        var stalled = await db.Books
            .Where(b => (b.Status == BookStatus.Queued || b.Status == BookStatus.Processing)
                && (b.LeaseExpiresAt == null || b.LeaseExpiresAt < now))
            .OrderBy(b => b.CreatedAt)
            .Select(b => b.Id)
            .Take(BatchSize)
            .ToListAsync(ct);

        var handedBack = 0;
        foreach (var bookId in stalled)
        {
            if (await ElectAsync(db, bookId, now, until, ct) && await queue.TryEnqueueAsync(bookId, ct))
            {
                handedBack++;
                logger.LogInformation("Book {BookId} was handed back to the import queue.", bookId);
            }
        }

        return handedBack;
    }

    /// <summary>The election: the update matches only while the book is still stalled, so one sweeper wins per interval.</summary>
    internal static async Task<bool> ElectAsync(MerlAInDbContext db, Guid bookId, DateTime now, DateTime until, CancellationToken ct) =>
        await db.Books
            .Where(b => b.Id == bookId
                && (b.Status == BookStatus.Queued || b.Status == BookStatus.Processing)
                && (b.LeaseExpiresAt == null || b.LeaseExpiresAt < now))
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.LeaseOwner, (string?)null).SetProperty(b => b.LeaseExpiresAt, until), ct) == 1;
}
