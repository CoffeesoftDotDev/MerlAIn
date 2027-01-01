using System.Collections.Concurrent;
using MerlAIn.Api.Books;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Tests;

/// <summary>The loop that keeps the worker subscribed, with a scripted broker connection instead of a sidecar.</summary>
public class ImportSubscriberTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    [Fact]
    public async Task A_subscription_that_ends_is_opened_again_and_the_state_follows()
    {
        var first = new FakeSubscription();
        var second = new FakeSubscription();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new ScriptedSource();
        source.Add(_ => Task.FromResult<IImportSubscription>(first));
        source.Add(async ct =>
        {
            await gate.Task.WaitAsync(ct);
            return second;
        });
        var state = new ImportSubscriptionState();
        var subscriber = NewSubscriber(source, state);

        await subscriber.StartAsync(CancellationToken.None);
        try
        {
            await WaitUntilAsync(() => state.Subscribed);
            Assert.Equal(1, source.Calls);

            // The sidecar went away: the stream ends, the worker is not subscribed until the next subscribe succeeds.
            first.End();
            await WaitUntilAsync(() => source.Calls == 2);
            Assert.False(state.Subscribed);
            Assert.True(first.Disposed);

            gate.SetResult();
            await WaitUntilAsync(() => state.Subscribed);
        }
        finally
        {
            await subscriber.StopAsync(CancellationToken.None);
        }

        Assert.False(state.Subscribed);
        Assert.True(second.Disposed);
    }

    [Fact]
    public async Task A_subscribe_that_fails_is_retried_until_it_succeeds()
    {
        var source = new ScriptedSource();
        source.Add(_ => Task.FromException<IImportSubscription>(new InvalidOperationException("The sidecar is not ready.")));
        source.Add(_ => Task.FromException<IImportSubscription>(new InvalidOperationException("The broker refused the password.")));
        var state = new ImportSubscriptionState();
        var subscriber = NewSubscriber(source, state);

        await subscriber.StartAsync(CancellationToken.None);
        try
        {
            await WaitUntilAsync(() => state.Subscribed);
            Assert.Equal(3, source.Calls);
        }
        finally
        {
            await subscriber.StopAsync(CancellationToken.None);
        }

        Assert.False(state.Subscribed);
    }

    [Fact]
    public async Task A_subscription_that_ends_as_soon_as_it_opens_is_never_reported_as_subscribed()
    {
        var early = new FakeSubscription();
        var source = new ScriptedSource();
        source.Add(_ => Task.FromResult<IImportSubscription>(early));
        var state = new ImportSubscriptionState();

        // A long delay: the subscription ends well inside the time it has to hold, as the SDK's does when the
        // sidecar is not there (it hands the subscription back all the same).
        var subscriber = NewSubscriber(source, state, delaySeconds: 30);

        await subscriber.StartAsync(CancellationToken.None);
        try
        {
            await WaitUntilAsync(() => source.Calls == 1);
            await Task.Delay(200);
            Assert.False(state.Subscribed);

            early.End();
            await WaitUntilAsync(() => early.Disposed);
            Assert.False(state.Subscribed);
            Assert.Equal(1, source.Calls);
        }
        finally
        {
            await subscriber.StopAsync(CancellationToken.None);
        }
    }

    private static DaprImportSubscriber NewSubscriber(IImportSubscriptionSource source, ImportSubscriptionState state, double delaySeconds = 0.02) => new(
        source,
        new AcknowledgingHandler(),
        state,
        Options.Create(new DaprOptions { ResubscribeDelaySeconds = delaySeconds }),
        NullLogger<DaprImportSubscriber>.Instance);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Patience);
        while (!condition())
        {
            try
            {
                await Task.Delay(10, timeout.Token);
            }
            catch (OperationCanceledException)
            {
                Assert.Fail("The expected state was not reached in time.");
            }
        }
    }

    private sealed class ScriptedSource : IImportSubscriptionSource
    {
        private readonly ConcurrentQueue<Func<CancellationToken, Task<IImportSubscription>>> _steps = new();
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public void Add(Func<CancellationToken, Task<IImportSubscription>> step) => _steps.Enqueue(step);

        // Once the script is over, the subscription stays open.
        public Task<IImportSubscription> SubscribeAsync(IImportMessageHandler handler, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            return _steps.TryDequeue(out var step) ? step(ct) : Task.FromResult<IImportSubscription>(new FakeSubscription());
        }
    }

    private sealed class FakeSubscription : IImportSubscription
    {
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Completion => _completion.Task;

        public bool Disposed { get; private set; }

        public void End() => _completion.TrySetResult();

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class AcknowledgingHandler : IImportMessageHandler
    {
        public Task<ImportMessageResult> HandleAsync(ReadOnlyMemory<byte> payload, string? traceparent, CancellationToken ct) =>
            Task.FromResult(ImportMessageResult.Done);
    }
}
