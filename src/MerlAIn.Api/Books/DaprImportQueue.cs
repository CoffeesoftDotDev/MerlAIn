using System.Text.Json.Serialization;
using Dapr.Messaging.PublishSubscribe;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Books;

/// <summary>The body of an import request: the id of the book, nothing else.</summary>
public sealed record ImportRequest([property: JsonPropertyName("bookId")] Guid BookId);

/// <summary>Hands the id of a book to the import workers through the Dapr sidecar of this process.</summary>
public sealed class DaprBookImportQueue(
    DaprPublishSubscribeClient client,
    IOptions<DaprOptions> options,
    ILogger<DaprBookImportQueue> logger) : IBookImportQueue
{
    public async ValueTask<bool> TryEnqueueAsync(Guid bookId, CancellationToken ct = default)
    {
        var dapr = options.Value;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(dapr.PublishTimeoutSeconds));
        try
        {
            await client.PublishEventAsync(dapr.PubSubName, dapr.ImportTopic, new ImportRequest(bookId), timeout.Token);
            return true;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The book stays Queued: the sweeper hands it over again once its grace period is over.
            logger.LogWarning("Could not hand book {BookId} over to the broker ({ErrorType}).", bookId, ex.GetType().Name);
            return false;
        }
    }
}
