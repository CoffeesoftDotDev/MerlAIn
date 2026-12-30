using System.Text.Json;
using MerlAIn.Api.Agent;
using MerlAIn.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace MerlAIn.Api.Answers;

public sealed record ThreadDto(Guid Id, string Title, DateTime UpdatedAt);

public sealed record MessageDto(long Id, string Role, string Text, Answer? Answer, DateTime CreatedAt);

public sealed record MessageRequest(string? Text);

/// <summary>Cited-answer conversations (the web app) and agent conversations (issue #21).</summary>
public static class ConversationEndpoints
{
    private const int MaxQuestionLength = 2000;
    private const string NewTitle = "Nouvelle conversation";

    public static void MapConversationEndpoints(this IEndpointRouteBuilder app)
    {
        var threads = app.MapGroup("/api/threads");
        var agent = app.MapGroup("/api/agent/threads");
        MapThreads(threads, ThreadKind.Chat);
        MapThreads(agent, ThreadKind.Agent);

        threads.MapPost("/{id:guid}/messages", async (Guid id, MessageRequest request, AnswerService answers, MerlAInDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var text = request.Text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > MaxQuestionLength)
            {
                return InvalidQuestion();
            }

            var thread = await db.Threads.FirstOrDefaultAsync(t => t.Id == id && t.Kind == ThreadKind.Chat, ct);
            if (thread is null)
            {
                return Results.NotFound();
            }

            var previous = await db.Messages.Where(m => m.ThreadId == id && m.Role == "user")
                .OrderByDescending(m => m.Id).Take(3).Select(m => m.Text).ToListAsync(ct);
            previous.Reverse();

            var answer = await answers.AskAsync(text, previous, ct);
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
            return Results.Ok(new { question = ToDto(question), reply = ToDto(reply) });
        });

        agent.MapPost("/{id:guid}/messages", async (Guid id, MessageRequest request, AgentConversations conversations, ILoggerFactory loggers, CancellationToken ct) =>
        {
            var text = request.Text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > MaxQuestionLength)
            {
                return InvalidQuestion();
            }

            try
            {
                var reply = await conversations.SendAsync(id, text, ct);
                return reply is null ? Results.NotFound() : Results.Ok(reply);
            }
            catch (ToolUnavailableException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (Exception ex) when (ModelErrors.IsProviderError(ex) && !ct.IsCancellationRequested)
            {
                loggers.CreateLogger("Agent").LogWarning(ex, "The model provider failed.");
                return Results.Problem(ModelErrors.Describe(ex), statusCode: StatusCodes.Status502BadGateway);
            }
        });
    }

    private static void MapThreads(RouteGroupBuilder group, ThreadKind kind)
    {
        group.MapGet("/", async (MerlAInDbContext db, CancellationToken ct) =>
            await db.Threads.Where(t => t.Kind == kind)
                .OrderByDescending(t => t.UpdatedAt)
                .Select(t => new ThreadDto(t.Id, t.Title, t.UpdatedAt))
                .ToListAsync(ct));

        group.MapPost("/", async (MerlAInDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var thread = new ChatThread { Id = Guid.NewGuid(), Kind = kind, Title = NewTitle, CreatedAt = now, UpdatedAt = now };
            db.Threads.Add(thread);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new ThreadDto(thread.Id, thread.Title, thread.UpdatedAt));
        });

        group.MapGet("/{id:guid}", async (Guid id, MerlAInDbContext db, CancellationToken ct) =>
        {
            if (!await db.Threads.AnyAsync(t => t.Id == id && t.Kind == kind, ct))
            {
                return Results.NotFound();
            }

            var messages = await db.Messages.Where(m => m.ThreadId == id).OrderBy(m => m.Id).ToListAsync(ct);
            return Results.Ok(messages.Select(ToDto));
        });
    }

    private static IResult InvalidQuestion() =>
        Results.Problem($"La question doit contenir entre 1 et {MaxQuestionLength} caractères.", statusCode: StatusCodes.Status400BadRequest);

    private static MessageDto ToDto(ChatMessageRecord m) => new(
        m.Id,
        m.Role,
        m.Text,
        m.AnswerJson is null ? null : JsonSerializer.Deserialize<Answer>(m.AnswerJson, JsonSerializerOptions.Web),
        m.CreatedAt);
}
