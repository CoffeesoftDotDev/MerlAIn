using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MerlAIn.Api.Books;
using MerlAIn.Api.Data;
using MerlAIn.Api.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MerlAIn.Api.Tests;

/// <summary>What the worker does with an import request, without a broker: the handler is called as the subscription would.</summary>
public class ImportMessageHandlerTests
{
    private const string PageOne = "Attaque furtive\nUn voleur inflige des degats bonus dans le dos de la cible.";
    private const string PageTwo = "Repos\nLe repos court rend des points de vie pour tous les heros.";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"bookId\":42}")]
    [InlineData("{\"bookId\":\"nope\"}")]
    [InlineData("{\"bookId\":\"00000000-0000-0000-0000-000000000000\"}")]
    public async Task A_request_without_a_valid_book_id_is_dropped_before_any_import(string body)
    {
        var scopes = new ThrowingScopeFactory();
        var handler = new ImportMessageHandler(scopes, new ListLogger<ImportMessageHandler>());

        var result = await handler.HandleAsync(Encoding.UTF8.GetBytes(body), null, CancellationToken.None);

        Assert.Equal(ImportMessageResult.Drop, result);
        Assert.Equal(0, scopes.Created);
    }

    [Fact]
    public async Task A_dropped_request_is_logged_without_its_content()
    {
        var logs = new ListLogger<ImportMessageHandler>();
        var handler = new ImportMessageHandler(new ThrowingScopeFactory(), logs);

        await handler.HandleAsync(Encoding.UTF8.GetBytes("{\"bookId\":\"private-title.pdf\"}"), null, CancellationToken.None);

        var entry = Assert.Single(logs.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.DoesNotContain("private-title", entry.Message);
    }

    [Fact]
    public async Task A_valid_request_imports_the_book_and_is_acknowledged()
    {
        var extractor = new GatedExtractor();
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne, PageTwo);

        var result = await HandlerFor(factory).HandleAsync(Request(id), null, CancellationToken.None);

        Assert.Equal(ImportMessageResult.Done, result);
        var book = await ReadAsync(factory, id);
        Assert.Equal(BookStatus.Ready, book.Status);
        Assert.Null(book.LeaseOwner);
        Assert.Equal([1, 2], extractor.Calls.Order());
    }

    [Fact]
    public async Task A_stop_in_the_middle_of_an_import_is_acknowledged_once_the_lease_is_given_back()
    {
        var extractor = new GatedExtractor(blockPage: 2);
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne, PageTwo);
        using var stop = new CancellationTokenSource();

        var handled = HandlerFor(factory).HandleAsync(Request(id), null, stop.Token);
        await extractor.Entered.WaitAsync(Patience);
        await stop.CancelAsync();

        Assert.Equal(ImportMessageResult.Done, await handled);
        var book = await ReadAsync(factory, id);
        Assert.Equal(BookStatus.Processing, book.Status);
        Assert.Null(book.LeaseOwner);
        Assert.True(book.LeaseExpiresAt <= factory.Clock.Now.UtcDateTime);
    }

    [Fact]
    public async Task A_request_that_arrives_after_the_stop_is_acknowledged_without_importing()
    {
        var extractor = new GatedExtractor();
        using var factory = NewFactory(extractor);
        var id = await UploadAsync(factory, PageOne);
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        var result = await HandlerFor(factory).HandleAsync(Request(id), null, stop.Token);

        Assert.Equal(ImportMessageResult.Done, result);
        Assert.Empty(extractor.Calls);
        Assert.Equal(BookStatus.Queued, (await ReadAsync(factory, id)).Status);
    }

    [Fact]
    public async Task An_importer_that_fails_is_acknowledged_and_logged()
    {
        var logs = new ListLogger<ImportMessageHandler>();
        var handler = new ImportMessageHandler(new ThrowingScopeFactory(throwOnUse: true), logs);
        var id = Guid.NewGuid();

        var result = await handler.HandleAsync(Request(id), null, CancellationToken.None);

        Assert.Equal(ImportMessageResult.Done, result);
        var entry = Assert.Single(logs.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains(id.ToString(), entry.Message);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    [Fact]
    public async Task The_import_span_continues_the_trace_of_the_request()
    {
        var spans = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == TelemetryServices.ImportWorker,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);
        var handler = new ImportMessageHandler(new ThrowingScopeFactory(throwOnUse: true), new ListLogger<ImportMessageHandler>());
        var id = Guid.NewGuid();
        const string traceId = "0af7651916cd43dd8448eb211c80319c";

        await handler.HandleAsync(Request(id), $"00-{traceId}-b7ad6b7169203331-01", CancellationToken.None);

        var span = Assert.Single(spans, s => s.GetTagItem("merlain.book.id")?.ToString() == id.ToString());
        Assert.Equal("import book", span.DisplayName);
        Assert.Equal(ActivityKind.Consumer, span.Kind);
        Assert.Equal(traceId, span.TraceId.ToString());
        Assert.Equal("b7ad6b7169203331", span.ParentSpanId.ToString());
        Assert.Equal(ActivityStatusCode.Error, span.Status);
    }

    private static byte[] Request(Guid id) => Encoding.UTF8.GetBytes($"{{\"bookId\":\"{id}\"}}");

    private static ImportMessageHandler HandlerFor(ApiFactory factory) => new(
        factory.Services.GetRequiredService<IServiceScopeFactory>(),
        new ListLogger<ImportMessageHandler>());

    private static ApiFactory NewFactory(IPageTextExtractor extractor) => new()
    {
        Services_ = services =>
        {
            // The test calls the handler itself.
            services.RemoveAll<IHostedService>();
            services.RemoveAll<IPageTextExtractor>();
            services.AddSingleton(extractor);
        },
    };

    private static async Task<Guid> UploadAsync(ApiFactory factory, params string[] pages)
    {
        var client = await factory.SignedInClientAsync();
        var upload = await client.PostAsync("/api/v1/books", Pdfs.Upload(Pdfs.Make(pages)));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        return (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Task<Book> ReadAsync(ApiFactory factory, Guid id) =>
        factory.WithScopeAsync(provider => provider.GetRequiredService<MerlAInDbContext>().Books.AsNoTracking().SingleAsync(b => b.Id == id));

    /// <summary>
    /// A scope factory for the cases where no importer must run (it counts the scopes) or where the importer fails
    /// (every service request throws, as a database that went away would).
    /// </summary>
    private sealed class ThrowingScopeFactory(bool throwOnUse = false) : IServiceScopeFactory
    {
        private int _created;

        public int Created => Volatile.Read(ref _created);

        public IServiceScope CreateScope()
        {
            Interlocked.Increment(ref _created);
            return new Scope(throwOnUse);
        }

        private sealed class Scope(bool throwOnUse) : IServiceScope, IServiceProvider
        {
            public IServiceProvider ServiceProvider => this;

            public object? GetService(Type serviceType) =>
                throwOnUse ? throw new InvalidOperationException("The database went away.") : null;

            public void Dispose()
            {
            }
        }
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Entries)
            {
                Entries.Add((logLevel, formatter(state, exception), exception));
            }
        }
    }
}
