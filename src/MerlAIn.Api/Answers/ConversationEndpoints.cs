using System.Security.Claims;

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
        var threads = app.MapGroup("/threads").WithTags(ApiTags.Conversations);

        threads.MapGet("", (ClaimsPrincipal user, ConversationStore store) => store.For(user).List().ToArray())
            .WithName("listChatThreads").WithSummary("Lists the conversations of the current session, most recent first.");

        threads.MapPost("", (ClaimsPrincipal user, ConversationStore store, TimeProvider clock) =>
            Results.Ok(store.For(user).Create(NewTitle, clock.GetUtcNow().UtcDateTime).ToThread()))
            .WithName("createChatThread").WithSummary("Creates an empty conversation, kept until sign-out, session expiry or server restart.")
            .Produces<ThreadDto>();

        threads.MapGet("/{id:guid}", (Guid id, ClaimsPrincipal user, ConversationStore store) =>
            store.For(user).Find(id) is { } conversation ? Results.Ok(conversation.Messages()) : Results.NotFound())
            .WithName("listChatMessages").WithSummary("Returns the messages of a conversation, oldest first.")
            .Produces<MessageDto[]>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        threads.MapPost("/{id:guid}/messages", async (Guid id, MessageRequest request, ClaimsPrincipal user, AnswerService answers, ConversationStore store, TimeProvider clock, CancellationToken ct) =>
        {
            var text = request.Text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > MaxQuestionLength)
            {
                return Results.Problem($"La question doit contenir entre 1 et {MaxQuestionLength} caractères.", statusCode: StatusCodes.Status400BadRequest);
            }

            var conversation = store.For(user).Find(id);
            if (conversation is null)
            {
                return Results.NotFound();
            }

            var answer = await answers.AskAsync(text, conversation.History(RememberedExchanges), ct);
            var now = clock.GetUtcNow().UtcDateTime;
            var question = new MessageDto(store.NextMessageId(), "user", text, null, now);
            var reply = new MessageDto(
                store.NextMessageId(),
                "assistant",
                answer.Interpretation ?? answer.Quote?.Excerpt ?? "Aucune réponse fiable trouvée.",
                answer,
                now);
            conversation.Add(question, reply, text.Length > 60 ? text[..60] + "…" : text);
            return Results.Ok(new MessageExchange(question, reply));
        })
            .WithName("sendChatMessage").WithSummary("Asks a question in a conversation and returns the cited answer.")
            .Produces<MessageExchange>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
