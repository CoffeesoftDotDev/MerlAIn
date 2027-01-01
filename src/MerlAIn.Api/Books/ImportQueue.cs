using System.Threading.Channels;

namespace MerlAIn.Api.Books;

/// <summary>Hands a book to whoever imports it.</summary>
public interface IBookImportQueue
{
    /// <summary>False when the request could not be handed over; never throws, except for cancellation.</summary>
    ValueTask<bool> TryEnqueueAsync(Guid bookId, CancellationToken ct = default);
}

/// <summary>The queue of a process that imports its own books: development, tests and a single container.</summary>
public sealed class InProcessBookImportQueue : IBookImportQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>();

    public ValueTask<bool> TryEnqueueAsync(Guid bookId, CancellationToken ct = default) =>
        ValueTask.FromResult(_channel.Writer.TryWrite(bookId));

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
