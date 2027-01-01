using Dapr.Messaging.PublishSubscribe;
using Google.Protobuf.WellKnownTypes;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Books;

/// <summary>
/// Subscribes to the import requests through the Dapr sidecar, with a streaming subscription that dials out:
/// the sidecar never calls the worker, so the worker opens no port for it.
/// </summary>
public sealed class DaprImportSubscriptionSource(
    DaprPublishSubscribeClient client,
    IOptions<DaprOptions> options,
    ILogger<DaprImportSubscriptionSource> logger) : IImportSubscriptionSource
{
    public async Task<IImportSubscription> SubscribeAsync(IImportMessageHandler handler, CancellationToken ct)
    {
        var dapr = options.Value;

        // No timeout: an import lasts as long as it lasts. One request at a time: the others wait in the broker,
        // where another worker can take them.
        var subscriptionOptions = new DaprSubscriptionOptions(new MessageHandlingPolicy(Timeout.InfiniteTimeSpan, TopicResponseAction.Retry))
        {
            MaximumQueuedMessages = 1,
            MaximumCleanupTimeout = TimeSpan.FromSeconds(10),
            ErrorHandler = ex =>
            {
                logger.LogWarning("The import subscription reported {ErrorType}: {Message}", ex.GetType().Name, ex.Message);
                return Task.CompletedTask;
            },
        };

        var subscription = await client.SubscribeAsync(
            dapr.PubSubName,
            dapr.ImportTopic,
            subscriptionOptions,
            (message, token) => ReceiveAsync(handler, message, token),
            ct);
        return new Subscription(subscription);
    }

    internal async Task<TopicResponseAction> ReceiveAsync(IImportMessageHandler handler, TopicMessage message, CancellationToken ct)
    {
        try
        {
            var result = await handler.HandleAsync(message.Data, TraceparentOf(message), ct);
            return result == ImportMessageResult.Drop ? TopicResponseAction.Drop : TopicResponseAction.Success;
        }
        catch (Exception ex)
        {
            // The handler never throws; an exception here would end the subscription, and the entry would stay pending.
            logger.LogError(ex, "An import request could not be handled.");
            return TopicResponseAction.Success;
        }
    }

    /// <summary>
    /// The trace context the publisher's sidecar put in the request. The sidecar delivers the extensions as protobuf
    /// values, whose ToString() is JSON: a string would keep its quotes and never parse as a trace context.
    /// </summary>
    internal static string? TraceparentOf(TopicMessage message) =>
        message.Extensions.TryGetValue("traceparent", out var value) && value.KindCase == Value.KindOneofCase.StringValue
            ? value.StringValue
            : null;

    private sealed class Subscription(IAsyncDisposable inner) : IImportSubscription
    {
        public Task Completion { get; } = ((IDaprSubscription)inner).Completion;

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
