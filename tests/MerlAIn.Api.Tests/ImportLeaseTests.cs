using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MerlAIn.Api.Books;
using MerlAIn.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

/// <summary>
/// The lease and the sweeper, without a broker: the importer and the sweeper are driven by hand. Leases expire
/// when the test clock moves; the real heartbeat period (a third of the lease) never elapses inside a test, except
/// in the two tests that use the shortest lease to watch the heartbeat itself.
/// </summary>
public class ImportLeaseTests
{
    private const string PageOne = "Attaque furtive\nUn voleur inflige des degats bonus dans le dos de la cible.";
    private const string PageTwo = "Repos\nLe repos court rend des points de vie pour tous les heros.";
    private const int LeaseSeconds = 120;
    private const int ShortLeaseSeconds = 3;
    private const int RequeueAfterSeconds = 300;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    [Fact]
    public async Task Two_importers_started_together_import_a_book_once()
    {
        var extractor = new GatedExtractor(blockPage: 1);
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne, PageTwo);

        var first = ProcessAsync(factory, id);
        var second = ProcessAsync(factory, id);

        // Whoever claimed the book stays on page 1 until it is released: only the other one can end by itself.
        var early = await Task.WhenAny(first, second).WaitAsync(Patience);
        Assert.Equal(ImportOutcome.Skipped, await early);
        extractor.Release();

        Assert.Equal(ImportOutcome.Completed, await (ReferenceEquals(early, first) ? second : first));
        Assert.Equal([1, 2], extractor.Calls.Order());
    }

    [Fact]
    public async Task A_book_held_by_an_importer_is_skipped_by_the_others()
    {
        var extractor = new GatedExtractor(blockPage: 1);
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne, PageTwo);

        var holder = ProcessAsync(factory, id);
        await extractor.Entered.WaitAsync(Patience);
        var owner = (await ReadAsync(factory, id)).LeaseOwner;

        Assert.NotNull(owner);
        Assert.Equal(ImportOutcome.Skipped, await ProcessAsync(factory, id));
        Assert.Equal(owner, (await ReadAsync(factory, id)).LeaseOwner);

        extractor.Release();
        Assert.Equal(ImportOutcome.Completed, await holder);
        Assert.Equal([1, 2], extractor.Calls.Order());
    }

    [Fact]
    public async Task A_delivery_for_a_finished_or_missing_book_is_skipped_and_reads_nothing()
    {
        var extractor = new GatedExtractor();
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne);
        Assert.Equal(ImportOutcome.Completed, await ProcessAsync(factory, id));
        extractor.Calls.Clear();

        Assert.Equal(ImportOutcome.Skipped, await ProcessAsync(factory, id));
        Assert.Equal(ImportOutcome.Skipped, await ProcessAsync(factory, Guid.NewGuid()));

        Assert.Empty(extractor.Calls);
    }

    [Fact]
    public async Task A_stopped_import_gives_the_book_back_and_resumes_at_its_next_page()
    {
        var extractor = new GatedExtractor(blockPage: 2);
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne, PageTwo);
        using var stop = new CancellationTokenSource();

        var stopped = ProcessAsync(factory, id, stop.Token);
        await extractor.Entered.WaitAsync(Patience);
        await stop.CancelAsync();

        Assert.Equal(ImportOutcome.Interrupted, await stopped);
        var book = await ReadAsync(factory, id);
        Assert.Equal(BookStatus.Processing, book.Status);
        Assert.Null(book.LeaseOwner);
        Assert.True(book.LeaseExpiresAt <= factory.Clock.Now.UtcDateTime);

        extractor.Calls.Clear();
        Assert.Equal(ImportOutcome.Completed, await ProcessAsync(factory, id));

        Assert.Equal([2], extractor.Calls);
        book = await ReadAsync(factory, id);
        Assert.Equal(BookStatus.Ready, book.Status);
        Assert.Null(book.LeaseOwner);
        Assert.Null(book.LeaseExpiresAt);
    }

    [Fact]
    public async Task An_importer_that_lost_its_lease_stops_without_marking_the_book_failed()
    {
        var extractor = new GatedExtractor(blockPage: 1);
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne, PageTwo);

        var stale = ProcessAsync(factory, id);
        await extractor.Entered.WaitAsync(Patience);
        factory.Clock.Now = factory.Clock.Now.AddMinutes(10);

        // Another importer takes the expired lease over and finishes the book while the first one is stuck on page 1.
        Assert.Equal(ImportOutcome.Completed, await ProcessAsync(factory, id));
        extractor.Release();

        Assert.Equal(ImportOutcome.Interrupted, await stale);
        var book = await ReadAsync(factory, id);
        Assert.Equal(BookStatus.Ready, book.Status);
        Assert.Null(book.Error);
        Assert.Null(book.LeaseOwner);
        Assert.Equal(2, await CountPagesAsync(factory, id));
    }

    [Fact]
    public async Task A_holder_that_renews_its_lease_keeps_the_book_past_the_lease_period()
    {
        var extractor = new GatedExtractor(blockPage: 1);
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne, PageTwo);
        var queue = new RecordingQueue();

        var holder = ProcessAsync(factory, id);
        await extractor.Entered.WaitAsync(Patience);
        var owner = (await ReadAsync(factory, id)).LeaseOwner!;

        factory.Clock.Now = factory.Clock.Now.AddSeconds(LeaseSeconds - 20);
        Assert.False(await RenewAsync(factory, id, "someone-else"));
        Assert.True(await RenewAsync(factory, id, owner));
        factory.Clock.Now = factory.Clock.Now.AddSeconds(LeaseSeconds - 20);

        // The first lease is over by now; the renewed one is not.
        Assert.Equal(ImportOutcome.Skipped, await ProcessAsync(factory, id));
        Assert.Equal(0, await SweeperFor(factory, queue).SweepOnceAsync(CancellationToken.None));
        Assert.Empty(queue.Requests);

        extractor.Release();
        Assert.Equal(ImportOutcome.Completed, await holder);
    }

    [Fact]
    public async Task The_heartbeat_extends_the_lease_while_the_import_runs()
    {
        var extractor = new GatedExtractor(blockPage: 1);
        using var factory = NewFactory(extractor, leaseSeconds: ShortLeaseSeconds);
        var id = await UploadAsync(factory, PageOne);

        var holder = ProcessAsync(factory, id);
        await extractor.Entered.WaitAsync(Patience);
        var claimed = (await ReadAsync(factory, id)).LeaseExpiresAt;

        // The heartbeat ticks every second on the real clock and stamps the lease with the test clock.
        factory.Clock.Now = factory.Clock.Now.AddSeconds(2);
        await WaitUntilAsync("the heartbeat to extend the lease", async () => (await ReadAsync(factory, id)).LeaseExpiresAt > claimed);

        extractor.Release();
        Assert.Equal(ImportOutcome.Completed, await holder);
    }

    [Fact]
    public async Task A_heartbeat_that_finds_another_holder_stops_the_import_without_another_write()
    {
        var extractor = new GatedExtractor(blockPage: 1);
        using var factory = NewFactory(extractor, leaseSeconds: ShortLeaseSeconds);
        var id = await UploadAsync(factory, PageOne, PageTwo);

        var stale = ProcessAsync(factory, id);
        await extractor.Entered.WaitAsync(Patience);
        await factory.WithScopeAsync(async provider =>
        {
            await provider.GetRequiredService<MerlAInDbContext>().Books
                .Where(b => b.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.LeaseOwner, "worker-2/taken"));
            return true;
        });

        // Nothing releases the extractor: only the heartbeat, which finds the other holder, can end the import.
        Assert.Equal(ImportOutcome.Interrupted, await stale.WaitAsync(Patience));
        var book = await ReadAsync(factory, id);
        Assert.Equal("worker-2/taken", book.LeaseOwner);
        Assert.Equal(BookStatus.Processing, book.Status);
        Assert.Null(book.Error);
        Assert.Equal(0, await CountPagesAsync(factory, id));
    }

    [Fact]
    public async Task The_sweeper_hands_a_stalled_book_back_once_per_interval()
    {
        using var factory = NewFactory(new GatedExtractor());
        var queue = new RecordingQueue();
        var sweeper = SweeperFor(factory, queue);
        var now = factory.Clock.Now.UtcDateTime;
        var expired = await AddBookAsync(factory, BookStatus.Processing, "dead/1", now.AddSeconds(-1));
        var legacy = await AddBookAsync(factory, BookStatus.Queued, null, null);
        await AddBookAsync(factory, BookStatus.Processing, "alive/1", now.AddHours(1));
        await AddBookAsync(factory, BookStatus.Queued, null, now.AddHours(1));
        await AddBookAsync(factory, BookStatus.Ready, null, null);

        Assert.Equal(2, await sweeper.SweepOnceAsync(CancellationToken.None));
        Assert.Equal(new[] { expired, legacy }.Order(), queue.Requests.Order());
        var again = await ReadAsync(factory, expired);
        Assert.Null(again.LeaseOwner);
        Assert.Equal(now.AddSeconds(RequeueAfterSeconds), again.LeaseExpiresAt);

        Assert.Equal(0, await sweeper.SweepOnceAsync(CancellationToken.None));

        factory.Clock.Now = factory.Clock.Now.AddSeconds(RequeueAfterSeconds + 1);
        Assert.Equal(2, await sweeper.SweepOnceAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Only_the_first_election_of_a_stalled_book_wins()
    {
        using var factory = NewFactory(new GatedExtractor());
        var now = factory.Clock.Now.UtcDateTime;
        var id = await AddBookAsync(factory, BookStatus.Processing, "dead/1", now.AddSeconds(-1));

        // Two sweepers that both listed the book before either elected a publisher.
        Task<bool> Elect() => factory.WithScopeAsync(provider => ImportSweeper.ElectAsync(
            provider.GetRequiredService<MerlAInDbContext>(), id, now, now.AddSeconds(RequeueAfterSeconds), CancellationToken.None));

        Assert.True(await Elect());
        Assert.False(await Elect());
    }

    [Fact]
    public async Task Two_sweepers_racing_for_a_book_elect_one_publisher()
    {
        using var factory = NewFactory(new GatedExtractor());
        var queue = new RecordingQueue();
        var id = await AddBookAsync(factory, BookStatus.Processing, "dead/1", factory.Clock.Now.UtcDateTime.AddSeconds(-1));

        var swept = await Task.WhenAll(
            SweeperFor(factory, queue).SweepOnceAsync(CancellationToken.None),
            SweeperFor(factory, queue).SweepOnceAsync(CancellationToken.None));

        Assert.Equal(1, swept.Sum());
        Assert.Equal([id], queue.Requests);
    }

    [Fact]
    public async Task A_failed_hand_over_keeps_the_upload_accepted_and_the_sweeper_recovers_the_book()
    {
        var extractor = new GatedExtractor();
        using var factory = NewFactory(extractor, new RecordingQueue(accepts: false));
        var id = await UploadAsync(factory, PageOne);
        Assert.Equal(BookStatus.Queued, (await ReadAsync(factory, id)).Status);

        var queue = new RecordingQueue();
        var sweeper = SweeperFor(factory, queue);
        Assert.Equal(0, await sweeper.SweepOnceAsync(CancellationToken.None));

        factory.Clock.Now = factory.Clock.Now.AddSeconds(RequeueAfterSeconds + 1);
        Assert.Equal(1, await sweeper.SweepOnceAsync(CancellationToken.None));
        Assert.Equal([id], queue.Requests);
        Assert.Equal(ImportOutcome.Completed, await ProcessAsync(factory, id));
    }

    [Fact]
    public async Task The_in_process_consumer_takes_over_the_book_of_a_crashed_run()
    {
        var extractor = new GatedExtractor();
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne, PageTwo);
        await factory.WithScopeAsync(async provider =>
        {
            var db = provider.GetRequiredService<MerlAInDbContext>();
            var book = await db.Books.SingleAsync();
            book.Status = BookStatus.Processing;
            book.LeaseOwner = "api/crashed";
            book.LeaseExpiresAt = factory.Clock.Now.UtcDateTime.AddMinutes(1);
            await db.SaveChangesAsync();
            return true;
        });

        var consumer = new InProcessImportConsumer(
            new InProcessBookImportQueue(),
            factory.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<InProcessImportConsumer>.Instance);
        await consumer.StartAsync(CancellationToken.None);
        try
        {
            await WaitForAsync(factory, id, BookStatus.Ready);
        }
        finally
        {
            await consumer.StopAsync(CancellationToken.None);
        }

        Assert.Equal([1, 2], extractor.Calls.Order());
    }

    private static ApiFactory NewFactory(IPageTextExtractor extractor, IBookImportQueue? queue = null, int leaseSeconds = LeaseSeconds)
    {
        var factory = new ApiFactory
        {
            Services_ = services =>
            {
                // The tests drive the importer and the sweeper themselves.
                services.RemoveAll<IHostedService>();
                services.RemoveAll<IPageTextExtractor>();
                services.AddSingleton(extractor);
                if (queue is not null)
                {
                    services.RemoveAll<IBookImportQueue>();
                    services.AddSingleton(queue);
                }
            },
        };
        factory.Settings["Import:LeaseSeconds"] = leaseSeconds.ToString(CultureInfo.InvariantCulture);
        return factory;
    }

    private static async Task<Guid> UploadAsync(ApiFactory factory, params string[] pages)
    {
        var client = await factory.SignedInClientAsync();
        var upload = await client.PostAsync("/api/v1/books", Pdfs.Upload(Pdfs.Make(pages)));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        return (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Task<ImportOutcome> ProcessAsync(ApiFactory factory, Guid id, CancellationToken ct = default) =>
        factory.WithScopeAsync(provider => provider.GetRequiredService<BookImporter>().ProcessAsync(id, ct));

    private static Task<bool> RenewAsync(ApiFactory factory, Guid id, string owner) =>
        factory.WithScopeAsync(provider => provider.GetRequiredService<BookImporter>().RenewLeaseAsync(id, owner, CancellationToken.None));

    private static ImportSweeper SweeperFor(ApiFactory factory, IBookImportQueue queue) => new(
        factory.Services.GetRequiredService<IServiceScopeFactory>(),
        queue,
        factory.Services.GetRequiredService<IOptions<ImportOptions>>(),
        NullLogger<ImportSweeper>.Instance);

    private static Task<Book> ReadAsync(ApiFactory factory, Guid id) =>
        factory.WithScopeAsync(provider => provider.GetRequiredService<MerlAInDbContext>().Books.AsNoTracking().SingleAsync(b => b.Id == id));

    private static Task<int> CountPagesAsync(ApiFactory factory, Guid id) =>
        factory.WithScopeAsync(provider => provider.GetRequiredService<MerlAInDbContext>().BookPages.CountAsync(p => p.BookId == id));

    private static async Task<Guid> AddBookAsync(ApiFactory factory, BookStatus status, string? owner, DateTime? leaseExpiresAt)
    {
        var book = new Book
        {
            Id = Guid.NewGuid(),
            Sha256 = Guid.NewGuid().ToString("N"),
            FileName = "livre.pdf",
            Title = "Livre",
            Status = status,
            CreatedAt = factory.Clock.Now.UtcDateTime,
            LeaseOwner = owner,
            LeaseExpiresAt = leaseExpiresAt,
        };
        await factory.WithScopeAsync(async provider =>
        {
            var db = provider.GetRequiredService<MerlAInDbContext>();
            db.Books.Add(book);
            await db.SaveChangesAsync();
            return true;
        });
        return book.Id;
    }

    private static async Task WaitForAsync(ApiFactory factory, Guid id, BookStatus status)
    {
        for (var i = 0; i < 200; i++)
        {
            if ((await ReadAsync(factory, id)).Status == status)
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail($"Expected {status}, got {(await ReadAsync(factory, id)).Status}");
    }

    private static async Task WaitUntilAsync(string what, Func<Task<bool>> condition)
    {
        for (var i = 0; i < 200; i++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail($"Timed out waiting for {what}.");
    }

    private sealed class RecordingQueue(bool accepts = true) : IBookImportQueue
    {
        public ConcurrentQueue<Guid> Requests { get; } = new();

        public ValueTask<bool> TryEnqueueAsync(Guid bookId, CancellationToken ct = default)
        {
            if (accepts)
            {
                Requests.Enqueue(bookId);
            }

            return ValueTask.FromResult(accepts);
        }
    }
}
