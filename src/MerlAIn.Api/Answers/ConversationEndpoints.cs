using System.Text.Json;
using MerlAIn.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace MerlAIn.Api.Answers;

public sealed record ThreadDto(Guid Id, string Title, DateTime UpdatedAt);

public sealed record MessageDto(long Id, string Role, string Text, Answer? Answer, DateTime CreatedAt);

public sealed record MessageRequest(string? Text);

public sealed record MessageExchange(MessageDto Question, MessageDto Reply);

/// <summary>Cited-answer conversations, led by the rules agent.</summary>
public static class ConversationEndpoints
{
    private const int MaxQuestionLength = 2000;
    private const int RememberedExchanges = 3;
    private const string NewTitle = "Nouvelle conversation";

    public static void MapConversationEndpoints(this IEndpointRouteBuilder app)
    {
        var threads = app.MapGroup("/threads");

        // Former agent conversations (issue #21) are listed with the others, as plain text.
        threads.MapGet("", async (MerlAInDbContext db, CancellationToken ct) =>
            await db.Threads.OrderByDescending(t => t.UpdatedAt)
                .Select(t => new ThreadDto(t.Id, t.Title, t.UpdatedAt))
                .ToListAsync(ct))
            .WithName("listChatThreads").WithSummary("Lists conversations, most recent first.");

        threads.MapPost("", async (MerlAInDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var thread = new ChatThread { Id = Guid.NewGuid(), Kind = ThreadKind.Chat, Title = NewTitle, CreatedAt = now, UpdatedAt = now };
            db.Threads.Add(thread);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new ThreadDto(thread.Id, thread.Title, thread.UpdatedAt));
        })
            .WithName("createChatThread").WithSummary("Creates an empty conversation.")
            .Produces<ThreadDto>();

        threads.MapGet("/{id:guid}", async (Guid id, MerlAInDbContext db, CancellationToken ct) =>
        {
            if (!await db.Threads.AnyAsync(t => t.Id == id, ct))
            {
                return Results.NotFound();
            }

            var messages = await db.Messages.Where(m => m.ThreadId == id).OrderBy(m => m.Id).ToListAsync(ct);
            return Results.Ok(messages.Select(ToDto));
        })
            .WithName("listChatMessages").WithSummary("Returns the messages of a conversation, oldest first.")
            .Produces<MessageDto[]>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        threads.MapPost("/{id:guid}/messages", async (Guid id, MessageRequest request, AnswerService answers, MerlAInDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var text = request.Text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > MaxQuestionLength)
            {
                return Results.Problem($"La question doit contenir entre 1 et {MaxQuestionLength} caractères.", statusCode: StatusCodes.Status400BadRequest);
            }

            var thread = await db.Threads.FirstOrDefaultAsync(t => t.Id == id, ct);
            if (thread is null)
            {
                return Results.NotFound();
            }

            var answer = await answers.AskAsync(text, await HistoryAsync(db, id, ct), ct);
            var now = clock.GetUtcNow().UtcDateTime;
            var question = new ChatMessageRecord { ThreadId = id, Role = "user", Text = text, CreatedAt = now };
            var reply = new ChatMessageRecord
            {
                ThreadId = id,
                Role = "assistant",
                Text = answer.Interpretation ?? answer.Quote?.Excerpt ?? "Aucune réponse fiable trouvée.",
                AnswerJson = JsonSerializer.Serialize(answer, JsonSerializerOptions.Web),
                CreatedAt = now,
            };
            db.Messages.Add(question);
            db.Messages.Add(reply);
            thread.UpdatedAt = now;
            if (thread.Title == NewTitle)
            {
                thread.Title = text.Length > 60 ? text[..60] + "…" : text;
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new MessageExchange(ToDto(question), ToDto(reply)));
        })
            .WithName("sendChatMessage").WithSummary("Asks a question in a conversation and returns the cited answer.")
            .Produces<MessageExchange>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    // Only the questions and interpretations: stored message texts can be book excerpts.
    private static async Task<List<Exchange>> HistoryAsync(MerlAInDbContext db, Guid threadId, CancellationToken ct)
    {
        var messages = await db.Messages.Where(m => m.ThreadId == threadId)
            .OrderByDescending(m => m.Id).Take(RememberedExchanges * 2).ToListAsync(ct);
        messages.Reverse();
        var history = new List<Exchange>();
        foreach (var message in messages)
        {
            if (message.Role == "user")
            {
                history.Add(new Exchange(message.Text, null));
            }
            else if (history.Count > 0 && ReadAnswer(message) is { Interpretation: { } interpretation })
            {
                history[^1] = history[^1] with { Interpretation = interpretation };
            }
        }

        return history;
    }

    private static Answer? ReadAnswer(ChatMessageRecord m) =>
        m.AnswerJson is null ? null : JsonSerializer.Deserialize<Answer>(m.AnswerJson, JsonSerializerOptions.Web);

    private static MessageDto ToDto(ChatMessageRecord m) => new(m.Id, m.Role, m.Text, ReadAnswer(m), m.CreatedAt);
}
