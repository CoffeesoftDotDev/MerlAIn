using System.Diagnostics;
using System.Text.Json;
using MerlAIn.Api.Telemetry;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Books;

/// <summary>What to tell the broker about an import request.</summary>
public enum ImportMessageResult
{
    /// <summary>Acknowledge it: it was handled, or the database and the sweeper own what is left to do.</summary>
    Done,

    /// <summary>Acknowledge it and forget it: it can never be handled.</summary>
    Drop,
}

/// <summary>Handles one import request that came out of the broker.</summary>
public interface IImportMessageHandler
{
    /// <summary>Never throws: an exception that escapes would tear the whole subscription down.</summary>
    Task<ImportMessageResult> HandleAsync(ReadOnlyMemory<byte> payload, string? traceparent, CancellationToken ct);
}

/// <summary>
/// Imports the book an import request names. The request is only a hint: whatever happens, the book's row and
/// its lease say what is left to do, and the sweeper hands back what the worker could not finish.
/// </summary>
public sealed class ImportMessageHandler(IServiceScopeFactory scopes, ILogger<ImportMessageHandler> logger) : IImportMessageHandler
{
    public async Task<ImportMessageResult> HandleAsync(ReadOnlyMemory<byte> payload, string? traceparent, CancellationToken ct)
    {
        if (!TryReadBookId(payload, out var bookId))
        {
            logger.LogWarning("An import request without a valid book id was dropped ({Length} bytes).", payload.Length);
            return ImportMessageResult.Drop;
        }

        var parent = ActivityContext.TryParse(traceparent, null, true, out var context) ? context : default;
        using var activity = ImportTelemetry.Source.StartActivity("import book", ActivityKind.Consumer, parent);
        activity?.SetTag("merlain.book.id", bookId.ToString());
        try
        {
            using var scope = scopes.CreateScope();
            var outcome = await scope.ServiceProvider.GetRequiredService<BookImporter>().ProcessAsync(bookId, ct);
            logger.LogInformation("Import request for book {BookId}: {Outcome}.", bookId, outcome);
            activity?.SetTag("merlain.import.outcome", outcome.ToString());
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            logger.LogInformation("Import request for book {BookId} stopped with the worker.", bookId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Import request for book {BookId} failed; the sweeper will hand the book back if it is unfinished.", bookId);
            activity?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
        }

        return ImportMessageResult.Done;
    }

    private static bool TryReadBookId(ReadOnlyMemory<byte> payload, out Guid bookId)
    {
        bookId = Guid.Empty;
        try
        {
            using var document = JsonDocument.Parse(payload);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("bookId", out var value)
                && value.ValueKind == JsonValueKind.String
                && Guid.TryParse(value.GetString(), out bookId)
                && bookId != Guid.Empty;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

/// <summary>Whether the worker is subscribed to the import requests now; its health endpoint reports it.</summary>
public sealed class ImportSubscriptionState
{
    private volatile bool _subscribed;

    public bool Subscribed
    {
        get => _subscribed;
        set => _subscribed = value;
    }
}

/// <summary>An open subscription to the import requests.</summary>
public interface IImportSubscription : IAsyncDisposable
{
    /// <summary>Completes when the subscription ends: the stream was lost, or the sidecar went away.</summary>
    Task Completion { get; }
}

/// <summary>Opens a subscription to the import requests; the only place that knows the broker's client.</summary>
public interface IImportSubscriptionSource
{
    /// <summary>Subscribes, and throws when it cannot. Each request goes to <paramref name="handler"/> alone.</summary>
    Task<IImportSubscription> SubscribeAsync(IImportMessageHandler handler, CancellationToken ct);
}

/// <summary>
/// Keeps the worker subscribed: when the subscription ends or cannot be opened (the sidecar restarted, the broker
/// went away), it waits a moment and subscribes again. The SDK hands back a subscription to a sidecar that is not
/// there and ends it a moment later, so the worker only counts as subscribed once a subscription has held for as
/// long as a retry would have waited.
/// </summary>
public sealed class DaprImportSubscriber(
    IImportSubscriptionSource source,
    IImportMessageHandler handler,
    ImportSubscriptionState state,
    IOptions<DaprOptions> options,
    ILogger<DaprImportSubscriber> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var delay = TimeSpan.FromSeconds(options.Value.ResubscribeDelaySeconds);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var subscription = await source.SubscribeAsync(handler, stoppingToken);
                var held = Task.Delay(delay, stoppingToken);
                if (await Task.WhenAny(subscription.Completion, held) == held && !stoppingToken.IsCancellationRequested)
                {
                    state.Subscribed = true;
                    logger.LogInformation("Subscribed to the import requests.");
                }

                // Throws the failure of a subscription that ended badly, and the cancellation of a stop.
                await subscription.Completion.WaitAsync(stoppingToken);
                logger.LogWarning("The import subscription ended; subscribing again.");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The import subscription failed; subscribing again.");
            }
            finally
            {
                state.Subscribed = false;
            }

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
