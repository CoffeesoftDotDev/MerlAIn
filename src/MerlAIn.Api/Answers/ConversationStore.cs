using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using MerlAIn.Api.Auth;

namespace MerlAIn.Api.Answers;

/// <summary>
/// Conversations are never persisted: each sign-in session has its own, held in memory until
/// sign-out, session expiry or server restart.
/// </summary>
public sealed class ConversationStore(TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, SessionConversations> _sessions = new();
    private long _lastMessageId;

    /// <summary>The conversations of the caller's session.</summary>
    public SessionConversations For(ClaimsPrincipal user)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var (key, session) in _sessions)
        {
            if (session.ExpiresAt <= now)
            {
                _sessions.TryRemove(key, out _);
            }
        }

        var expiresAt = new DateTime(long.Parse(user.FindFirstValue(SessionAuthenticationHandler.ExpiryClaim)!, CultureInfo.InvariantCulture));
        return _sessions.GetOrAdd(Key(user), _ => new SessionConversations(expiresAt));
    }

    public void Forget(ClaimsPrincipal user) => _sessions.TryRemove(Key(user), out _);

    public int SessionCount => _sessions.Count;

    private static string Key(ClaimsPrincipal user) => user.FindFirstValue(SessionAuthenticationHandler.SessionClaim)!;

    public long NextMessageId() => Interlocked.Increment(ref _lastMessageId);
}

public sealed class SessionConversations(DateTime expiresAt)
{
    private readonly ConcurrentDictionary<Guid, Conversation> _conversations = new();

    public DateTime ExpiresAt { get; } = expiresAt;

    public Conversation Create(string title, DateTime now)
    {
        var conversation = new Conversation(Guid.NewGuid(), title, now);
        _conversations[conversation.Id] = conversation;
        return conversation;
    }

    public Conversation? Find(Guid id) => _conversations.GetValueOrDefault(id);

    public IEnumerable<ThreadDto> List() =>
        _conversations.Values.Select(c => c.ToThread()).OrderByDescending(t => t.UpdatedAt);
}

public sealed class Conversation(Guid id, string title, DateTime createdAt)
{
    private readonly Lock _gate = new();
    private readonly List<MessageDto> _messages = [];
    private string _title = title;
    private DateTime _updatedAt = createdAt;

    public Guid Id { get; } = id;

    public ThreadDto ToThread()
    {
        lock (_gate)
        {
            return new ThreadDto(Id, _title, _updatedAt);
        }
    }

    public MessageDto[] Messages()
    {
        lock (_gate)
        {
            return [.. _messages];
        }
    }

    // Only the questions and interpretations: reply texts can be book excerpts.
    public List<Exchange> History(int exchanges) =>
        [.. Messages().Chunk(2).TakeLast(exchanges).Select(pair => new Exchange(pair[0].Text, pair[1].Answer?.Interpretation))];

    /// <summary>Records one exchange; <paramref name="title"/> names a conversation that had no question yet.</summary>
    public void Add(MessageDto question, MessageDto reply, string title)
    {
        lock (_gate)
        {
            if (_messages.Count == 0)
            {
                _title = title;
            }

            _messages.Add(question);
            _messages.Add(reply);
            _updatedAt = reply.CreatedAt;
        }
    }
}
