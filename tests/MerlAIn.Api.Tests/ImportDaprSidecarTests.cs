using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Dapr.Messaging.PublishSubscribe;
using Google.Protobuf.WellKnownTypes;
using MerlAIn.Api.Books;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

/// <summary>
/// The Dapr adapters. The first test runs against a real sidecar and a real broker, by hand: it is skipped unless
/// <c>MERLAIN_DAPR_TEST_GRPC_ENDPOINT</c> is the gRPC address of a sidecar that loads a pub/sub component
/// (named <c>pubsub</c>, or <c>MERLAIN_DAPR_TEST_PUBSUB</c>). The others need neither: they cover what the
/// adapters decide around the SDK.
/// </summary>
public class ImportDaprSidecarTests
{
    // Nothing listens on the discard port: a client that dials it finds no sidecar.
    private const string NoSidecar = "http://127.0.0.1:9";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [DaprSidecarFact]
    public async Task A_published_request_reaches_the_subscription_once_with_its_body_and_trace()
    {
        var endpoint = Environment.GetEnvironmentVariable(DaprSidecarFactAttribute.EndpointVariable)!;
        var pubsub = Environment.GetEnvironmentVariable(DaprSidecarFactAttribute.PubSubVariable);
        var options = Options.Create(new DaprOptions
        {
            GrpcEndpoint = endpoint,
            PubSubName = string.IsNullOrWhiteSpace(pubsub) ? "pubsub" : pubsub,

            // A topic of its own: nothing an earlier run left in the broker can reach this one.
            ImportTopic = $"book.import.requested.test-{Guid.NewGuid():N}",
        });
        using var client = new DaprPublishSubscribeClientBuilder().UseGrpcEndpoint(endpoint).Build();
        var queue = new DaprBookImportQueue(client, options, NullLogger<DaprBookImportQueue>.Instance);
        var source = new DaprImportSubscriptionSource(client, options, NullLogger<DaprImportSubscriptionSource>.Instance);
        var handler = new RecordingHandler();
        using var tracing = new ActivitySource("MerlAIn.Api.Tests.Dapr");
        using var listener = new ActivityListener
        {
            ShouldListenTo = candidate => candidate.Name == tracing.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        var id = Guid.NewGuid();

        await using var subscription = await source.SubscribeAsync(handler, CancellationToken.None);
        using var publishing = tracing.StartActivity("publish an import request");
        Assert.NotNull(publishing);
        Assert.True(await queue.TryEnqueueAsync(id));

        await handler.First.WaitAsync(Patience);
        await Task.Delay(TimeSpan.FromSeconds(2));

        var received = Assert.Single(handler.Received);
        Assert.Equal($"{{\"bookId\":\"{id}\"}}", received.Body);
        Assert.True(ActivityContext.TryParse(received.Traceparent, null, out var parent));
        Assert.Equal(publishing.TraceId, parent.TraceId);
    }

    [Fact]
    public void The_trace_context_is_read_from_the_protobuf_value_the_sidecar_delivers()
    {
        const string traceparent = "00-1a29da2aa4c1401d2da98308f7b1f268-6e613964b3ff0be0-03";

        var read = DaprImportSubscriptionSource.TraceparentOf(Message(new Dictionary<string, Value>
        {
            ["traceparent"] = Value.ForString(traceparent),
            ["tracestate"] = Value.ForString(""),
        }));

        Assert.Equal(traceparent, read);
        Assert.True(ActivityContext.TryParse(read, null, out _));
        Assert.Null(DaprImportSubscriptionSource.TraceparentOf(Message(new Dictionary<string, Value>())));
        Assert.Null(DaprImportSubscriptionSource.TraceparentOf(Message(new Dictionary<string, Value> { ["traceparent"] = Value.ForNumber(1) })));
    }

    [Fact]
    public async Task The_outcome_of_the_handler_decides_what_the_sidecar_is_told()
    {
        using var client = new DaprPublishSubscribeClientBuilder().UseGrpcEndpoint(NoSidecar).Build();
        var source = new DaprImportSubscriptionSource(client, Options.Create(new DaprOptions()), NullLogger<DaprImportSubscriptionSource>.Instance);
        var message = Message(new Dictionary<string, Value>());

        Assert.Equal(TopicResponseAction.Success, await source.ReceiveAsync(new ScriptedHandler(ImportMessageResult.Done), message, CancellationToken.None));
        Assert.Equal(TopicResponseAction.Drop, await source.ReceiveAsync(new ScriptedHandler(ImportMessageResult.Drop), message, CancellationToken.None));

        // An exception would end the whole subscription and leave the entry pending: it is acknowledged instead.
        Assert.Equal(TopicResponseAction.Success, await source.ReceiveAsync(new ScriptedHandler(null), message, CancellationToken.None));
    }

    [Fact]
    public async Task A_sidecar_that_is_not_there_fails_the_hand_over_without_throwing()
    {
        using var client = new DaprPublishSubscribeClientBuilder().UseGrpcEndpoint(NoSidecar).Build();
        var options = Options.Create(new DaprOptions { GrpcEndpoint = NoSidecar, PublishTimeoutSeconds = 1 });
        var queue = new DaprBookImportQueue(client, options, NullLogger<DaprBookImportQueue>.Instance);

        Assert.False(await queue.TryEnqueueAsync(Guid.NewGuid()));
    }

    private static TopicMessage Message(IReadOnlyDictionary<string, Value> extensions) =>
        new("id", "merlain-api", "com.dapr.event.sent", "1.0", "application/json", "book.import.requested", "pubsub")
        {
            Extensions = extensions,
        };

    private sealed class ScriptedHandler(ImportMessageResult? result) : IImportMessageHandler
    {
        public Task<ImportMessageResult> HandleAsync(ReadOnlyMemory<byte> payload, string? traceparent, CancellationToken ct) =>
            result is { } known ? Task.FromResult(known) : throw new InvalidOperationException("The handler broke its contract.");
    }

    private sealed class RecordingHandler : IImportMessageHandler
    {
        private readonly TaskCompletionSource _first = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ConcurrentQueue<(string Body, string? Traceparent)> Received { get; } = new();

        public Task First => _first.Task;

        public Task<ImportMessageResult> HandleAsync(ReadOnlyMemory<byte> payload, string? traceparent, CancellationToken ct)
        {
            Received.Enqueue((Encoding.UTF8.GetString(payload.Span), traceparent));
            _first.TrySetResult();
            return Task.FromResult(ImportMessageResult.Done);
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class DaprSidecarFactAttribute : FactAttribute
    {
        public const string EndpointVariable = "MERLAIN_DAPR_TEST_GRPC_ENDPOINT";
        public const string PubSubVariable = "MERLAIN_DAPR_TEST_PUBSUB";

        public DaprSidecarFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EndpointVariable)))
            {
                Skip = $"Set {EndpointVariable} to the gRPC address of a Dapr sidecar with a pub/sub component to run the Dapr adapter test.";
            }
        }
    }
}
