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

        threads.MapGet("", (ClaimsPrincipal user, ConversationStore store, CancellationToken ct) => store.ListAsync(AccountId(user), ct))
            .WithName("listChatThreads").WithSummary("Lists the account's conversations of the last 30 days, most recent first.");

        threads.MapPost("", async (ClaimsPrincipal user, ConversationStore store, CancellationToken ct) =>
            Results.Ok(await store.CreateAsync(AccountId(user), NewTitle, ct)))
            .WithName("createChatThread").WithSummary("Creates an empty conversation, kept 30 days after its last exchange.")
            .Produces<ThreadDto>();

        threads.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, ConversationStore store, CancellationToken ct) =>
            await store.MessagesAsync(AccountId(user), id, ct) is { } messages ? Results.Ok(messages) : Results.NotFound())
            .WithName("listChatMessages").WithSummary("Returns the messages of a conversation, oldest first.")
            .Produces<MessageDto[]>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        threads.MapPost("/{id:guid}/messages", async (Guid id, MessageRequest request, ClaimsPrincipal user, AnswerService answers, ConversationStore store, CancellationToken ct) =>
        {
            var text = request.Text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > MaxQuestionLength)
            {
                return Results.Problem($"La question doit contenir entre 1 et {MaxQuestionLength} caractères.", statusCode: StatusCodes.Status400BadRequest);
            }

            var accountId = AccountId(user);
            var messages = await store.MessagesAsync(accountId, id, ct);
            if (messages is null)
            {
                return Results.NotFound();
            }

            // Only the questions and interpretations: reply texts can be book excerpts.
            List<Exchange> history = [.. messages.Chunk(2).TakeLast(RememberedExchanges)
                .Select(pair => new Exchange(pair[0].Text, pair[1].Answer?.Interpretation))];
            var answer = await answers.AskAsync(text, history, ct);
            var exchange = await store.AddExchangeAsync(
                accountId,
                id,
                text,
                answer.Interpretation ?? answer.Quote?.Excerpt ?? "Aucune réponse fiable trouvée.",
                answer,
                text.Length > 60 ? text[..60] + "…" : text,
                ct);
            return exchange is null ? Results.NotFound() : Results.Ok(exchange);
        })
            .WithName("sendChatMessage").WithSummary("Asks a question in a conversation and returns the cited answer.")
            .Produces<MessageExchange>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static Guid AccountId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
