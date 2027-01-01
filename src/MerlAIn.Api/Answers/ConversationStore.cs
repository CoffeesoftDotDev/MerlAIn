using System.Security.Cryptography;
using System.Text.Json;
using MerlAIn.Api.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace MerlAIn.Api.Answers;

/// <summary>
/// Conversations belong to the account, are stored encrypted per account and are kept 30 days after their last
/// exchange (ADR 0012).
/// </summary>
public sealed class ConversationStore(MerlAInDbContext db, IDataProtectionProvider protection, TimeProvider clock)
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    // Changing the application name or these purposes makes stored conversations unreadable.
    public const string ApplicationName = "MerlAIn";
    private const string Purpose = "MerlAIn.Conversations";

    private static readonly JsonSerializerOptions Json = CreateJson();

    public static IDataProtector Protector(IDataProtectionProvider provider, Guid accountId) =>
        provider.CreateProtector(Purpose, accountId.ToString("D"));

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private IQueryable<StoredConversation> Kept(Guid accountId)
    {
        var cutoff = Now - Retention;
        return db.Conversations.AsNoTracking().Where(c => c.AccountId == accountId && c.UpdatedAt >= cutoff);
    }

    /// <summary>The account's readable conversations, most recent first.</summary>
    public async Task<ThreadDto[]> ListAsync(Guid accountId, CancellationToken ct)
    {
        var protector = Protector(protection, accountId);
        var conversations = await Kept(accountId).OrderByDescending(c => c.UpdatedAt).ToListAsync(ct);
        return [.. conversations
            .Select(c => Unprotect(protector, c.Title) is { } title ? new ThreadDto(c.Id, title, c.UpdatedAt) : null)
            .OfType<ThreadDto>()];
    }

    public async Task<ThreadDto> CreateAsync(Guid accountId, string title, CancellationToken ct)
    {
        var now = Now;
        var conversation = new StoredConversation
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            Title = Protector(protection, accountId).Protect(title),
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct);
        return new ThreadDto(conversation.Id, title, now);
    }

    /// <summary>
    /// The messages, oldest first; null when the account has no such conversation, or it expired or cannot be read.
    /// </summary>
    public async Task<MessageDto[]?> MessagesAsync(Guid accountId, Guid id, CancellationToken ct)
    {
        var protector = Protector(protection, accountId);
        var title = await Kept(accountId).Where(c => c.Id == id).Select(c => c.Title).FirstOrDefaultAsync(ct);
        if (title is null || Unprotect(protector, title) is null)
        {
            return null;
        }

        var messages = await db.ConversationMessages.AsNoTracking()
            .Where(m => m.ConversationId == id).OrderBy(m => m.Id).ToListAsync(ct);
        var result = new List<MessageDto>(messages.Count);
        foreach (var message in messages)
        {
            var text = Unprotect(protector, message.Text);
            var answer = message.Answer is null ? null : Unprotect(protector, message.Answer);
            if (text is null || (message.Answer is not null && answer is null))
            {
                return null;
            }

            result.Add(new MessageDto(
                message.Id,
                message.Role,
                text,
                answer is null ? null : JsonSerializer.Deserialize<Answer>(answer, Json),
                message.CreatedAt));
        }

        return [.. result];
    }

    /// <summary>
    /// Records one exchange; <paramref name="title"/> names a conversation that had no question yet. Null when the
    /// conversation was deleted in the meantime.
    /// </summary>
    public async Task<MessageExchange?> AddExchangeAsync(
        Guid accountId, Guid id, string question, string replyText, Answer answer, string title, CancellationToken ct)
    {
        var protector = Protector(protection, accountId);
        var now = Now;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Locks the row first, so the purge cannot delete it before the messages are written.
        var updated = await db.Conversations.Where(c => c.Id == id && c.AccountId == accountId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UpdatedAt, now), ct);
        if (updated == 0)
        {
            return null;
        }

        if (!await db.ConversationMessages.AnyAsync(m => m.ConversationId == id, ct))
        {
            var protectedTitle = protector.Protect(title);
            await db.Conversations.Where(c => c.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Title, protectedTitle), ct);
        }

        var asked = new StoredMessage
        {
            ConversationId = id,
            Role = "user",
            Text = protector.Protect(question),
            CreatedAt = now,
        };
        var replied = new StoredMessage
        {
            ConversationId = id,
            Role = "assistant",
            Text = protector.Protect(replyText),
            Answer = protector.Protect(JsonSerializer.Serialize(answer, Json)),
            CreatedAt = now,
        };
        db.ConversationMessages.AddRange(asked, replied);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new MessageExchange(
            new MessageDto(asked.Id, asked.Role, question, null, now),
            new MessageDto(replied.Id, replied.Role, replyText, answer, now));
    }

    /// <summary>Deletes the conversations whose last exchange is more than 30 days old, with their messages.</summary>
    public Task<int> PurgeAsync(CancellationToken ct)
    {
        var cutoff = Now - Retention;
        return db.Conversations.Where(c => c.UpdatedAt < cutoff).ExecuteDeleteAsync(ct);
    }

    // Lost keys make a conversation unreadable: it is hidden, not an error. A failed Protect stays an error.
    private static string? Unprotect(IDataProtector protector, string value)
    {
        try
        {
            return protector.Unprotect(value);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static JsonSerializerOptions CreateJson()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        ApiJson.Configure(options);
        return options;
    }
}
