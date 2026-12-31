using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MerlAIn.Api.Agent;
using MerlAIn.Api.Answers;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;

namespace MerlAIn.Api.Tests;

/// <summary>Conversation led by the agent, over the real in-memory MCP server.</summary>
public class AgentTests
{
    private static readonly Guid BookId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private const string Rule = "A sneak attack deals two extra dice. It needs an ally next to the target.";

    [Fact]
    public async Task Agent_telemetry_traces_model_and_tool_without_conversation_content()
    {
        var activities = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == RulesAgent.TelemetrySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activities.Add,
        };
        ActivitySource.AddActivityListener(listener);
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        const string question = "sensitive unique question";
        const string query = "sensitive unique query";
        const string reply = "sensitive unique answer";
        factory.Chat.Reply = FakeModel.SearchThen(query, _ =>
            FakeModel.Json(new { supported = true, passageIds = new[] { "P1" }, text = reply }));

        await AskAsync(factory, question);

        var agent = Assert.Single(activities, a => a.DisplayName.StartsWith("invoke_agent", StringComparison.Ordinal));
        var modelCalls = activities.Where(a => a.DisplayName.StartsWith("chat", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, modelCalls.Count);
        Assert.All(modelCalls, call => Assert.Equal(agent.TraceId, call.TraceId));
        Assert.Contains(activities, a => a.DisplayName.StartsWith("execute_tool", StringComparison.Ordinal)
            && a.TraceId == agent.TraceId);
        var telemetry = Snapshot(activities);
        Assert.DoesNotContain(question, telemetry);
        Assert.DoesNotContain(query, telemetry);
        Assert.DoesNotContain(reply, telemetry);
        Assert.DoesNotContain(Rule, telemetry);
    }

    [Fact]
    public async Task Agent_telemetry_does_not_record_provider_exception_messages()
    {
        var activities = new ConcurrentBag<Activity>();
        using var provider = Sdk.CreateTracerProviderBuilder()
            .AddSource(RulesAgent.TelemetrySourceName)
            .AddProcessor(new AgentTelemetryProcessor())
            .Build();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == RulesAgent.TelemetrySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activities.Add,
        };
        ActivitySource.AddActivityListener(listener);
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        const string secret = "sensitive provider exception";
        factory.Chat.Reply = _ => throw new HttpRequestException(secret);

        var answer = await AskAsync(factory, "sneak attack");

        Assert.Equal("passages", answer.GetProperty("status").GetString());
        Assert.Contains(activities, activity => activity.Status == ActivityStatusCode.Error);
        var telemetry = Snapshot(activities);
        Assert.DoesNotContain(secret, telemetry);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tool_calls_are_logged_with_content_only_when_capture_is_enabled(bool capture)
    {
        var activities = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == RulesAgent.TelemetrySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activities.Add,
        };
        ActivitySource.AddActivityListener(listener);
        var logs = new LogCollector();
        var api = new ApiFactory { Services_ = s => s.AddSingleton<ILoggerProvider>(logs) }.WithModel();
        api.Settings["OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT"] = capture ? "true" : "false";
        using var factory = await SeededAsync(api);
        const string query = "sneak attack zebra";
        factory.Chat.Reply = FakeModel.SearchThen(query, _ => FakeModel.Json(new { supported = false }));

        await AskAsync(factory, "sneak attack");

        var tool = logs.Entries.Where(e => e.Category == RulesAgent.ToolLogCategory).Select(e => e.Message).ToList();
        Assert.Contains(tool, m => m.Contains("search_rules") && m.Contains("1 queries") && m.Contains(") ok in "));
        Assert.DoesNotContain(tool, m => m.Contains(query) || m.Contains("extra dice"));
        var content = logs.Entries.Where(e => e.Category == RulesAgent.ToolContentLogCategory)
            .Select(e => e.Message).ToList();
        Assert.Equal(capture, content.Any(m => m.Contains(query)));
        Assert.Equal(capture, content.Any(m => m.Contains("extra dice")));
        Assert.Equal(capture, Snapshot(activities).Contains(query));
    }

    [Fact]
    public void Exported_conversation_logs_keep_the_exception_type_only()
    {
        var records = new RecordCollector();
        using var loggers = LoggerFactory.Create(logging => logging.AddOpenTelemetry(options =>
        {
            options.AddProcessor(new AgentLogProcessor());
            options.AddProcessor(records);
        }));

        loggers.CreateLogger("MerlAIn.Api.Answers.AnswerService")
            .LogWarning(new HttpRequestException("secret"), "Provider failed.");
        loggers.CreateLogger("MerlAIn.Api.Books.BookImport")
            .LogWarning(new InvalidOperationException("disk"), "Import failed.");

        Assert.Null(records.Records[0].Exception);
        Assert.Equal(typeof(HttpRequestException).FullName, records.Records[0].ExceptionType);
        Assert.Equal("disk", records.Records[1].Exception?.Message);
    }

    private sealed class LogCollector : ILoggerProvider, ILogger
    {
        private readonly string _category;

        public LogCollector() : this("", new ConcurrentQueue<(string, string)>()) { }

        private LogCollector(string category, ConcurrentQueue<(string Category, string Message)> entries) =>
            (_category, Entries) = (category, entries);

        public ConcurrentQueue<(string Category, string Message)> Entries { get; }

        public ILogger CreateLogger(string categoryName) => new LogCollector(categoryName, Entries);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Enqueue((_category, formatter(state, exception)));

        public void Dispose() { }
    }

    private sealed class RecordCollector : BaseProcessor<LogRecord>
    {
        public List<(Exception? Exception, string? ExceptionType)> Records { get; } = [];

        // LogRecord instances are pooled: copy what the assertions need.
        public override void OnEnd(LogRecord record) => Records.Add((record.Exception,
            record.Attributes?.FirstOrDefault(a => a.Key == "exception.type").Value as string));
    }

    private static string Snapshot(IEnumerable<Activity> activities) => string.Join(" ", activities.SelectMany(a =>
        new[] { a.DisplayName, a.StatusDescription }
            .Concat(a.TagObjects.Select(t => t.Value?.ToString()))
            .Concat(a.Baggage.Select(b => b.Value))
            .Concat(a.Events.SelectMany(e => e.Tags.Select(t => t.Value?.ToString())))
            .Concat(a.Links.SelectMany(l => (l.Tags ?? []).Select(t => t.Value?.ToString())))));

    [Fact]
    public async Task The_agent_searches_cites_and_remembers_only_the_exchanges()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        var toolResults = new List<string>();
        factory.Chat.Reply = FakeModel.SearchThen("sneak attack", result =>
        {
            toolResults.Add(result);
            return FakeModel.Json(new { supported = true, passageIds = new[] { "P1" }, form = "none", text = "Deux dés de plus." });
        });
        var client = await factory.SignedInClientAsync();
        var thread = await NewThreadAsync(client);

        var first = await SendAsync(client, thread, "Comment réussir une attaque furtive ?");

        Assert.Equal("answered", first.GetProperty("status").GetString());
        Assert.Equal(7, first.GetProperty("citations")[0].GetProperty("page").GetInt32());
        Assert.Contains("[P1] Core Rules (", toolResults[0]);
        Assert.Contains("p. 7 — Combat", toolResults[0]);
        Assert.Contains(factory.Chat.Requests[0], m => m.Role == ChatRole.System && m.Text.Contains("en"));

        factory.Chat.Requests.Clear();
        await SendAsync(client, thread, "Et pour les elfes ?");
        var request = factory.Chat.Requests[0];
        Assert.Contains(request, m => m.Role == ChatRole.User && m.Text == "Comment réussir une attaque furtive ?");
        Assert.Contains(request, m => m.Role == ChatRole.Assistant && m.Text == "Deux dés de plus.");
        Assert.DoesNotContain(request, m => m.Text.Contains("extra dice"));

        factory.Chat.Requests.Clear();
        await SendAsync(client, await NewThreadAsync(client), "Autre sujet ?");
        Assert.DoesNotContain(factory.Chat.Requests[0], m => m.Text.Contains("furtive ?"));
    }

    [Fact]
    public async Task Conversations_only_exist_within_their_sign_in_session()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var otherSession = await factory.SignedInClientAsync();
        var thread = await NewThreadAsync(client);
        await SendAsync(client, thread, "Comment fonctionne l'Espoir ?");

        Assert.Equal(2, (await client.GetFromJsonAsync<JsonElement>($"/api/v1/threads/{thread}")).GetArrayLength());
        Assert.Equal(0, (await otherSession.GetFromJsonAsync<JsonElement>("/api/v1/threads")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await otherSession.GetAsync($"/api/v1/threads/{thread}")).StatusCode);

        // A second host on the same database stands for a restart: the session survives, not its conversations.
        using var restarted = factory.WithWebHostBuilder(_ => { });
        var afterRestart = restarted.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        afterRestart.DefaultRequestHeaders.Add("Cookie", client.DefaultRequestHeaders.GetValues("Cookie"));
        Assert.Equal(0, (await afterRestart.GetFromJsonAsync<JsonElement>("/api/v1/threads")).GetArrayLength());

        (await client.PostAsync("/api/v1/auth/logout", null)).EnsureSuccessStatusCode();
        // Signing out frees the memory: only the other session is left.
        Assert.Equal(1, factory.Services.GetRequiredService<ConversationStore>().SessionCount);

        // An expired session's conversations are freed by the next session that uses the store.
        factory.Clock.Now = factory.Clock.Now.AddDays(31);
        var later = await factory.SignedInClientAsync();
        (await later.GetAsync("/api/v1/threads")).EnsureSuccessStatusCode();
        Assert.Equal(1, factory.Services.GetRequiredService<ConversationStore>().SessionCount);
    }

    [Fact]
    public async Task A_question_outside_the_books_gives_no_reliable_answer()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = _ => [];
        var toolResult = "";
        factory.Chat.Reply = FakeModel.SearchThen("potion", result =>
        {
            toolResult = result;
            return FakeModel.Json(new { supported = true, passageIds = new[] { "P1" }, text = "Trois pièces d'or." });
        });

        var reply = await AskAsync(factory, "Combien coûte une potion ?");

        Assert.Equal(RulesToolGateway.NoEvidence, toolResult);
        Assert.Equal("no_reliable_answer", reply.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, reply.GetProperty("interpretation").ValueKind);
    }

    [Fact]
    public async Task A_failing_search_is_reported_not_treated_as_empty()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = _ => throw new SearchUnavailableException("La recherche est indisponible.");
        var toolResult = "";
        factory.Chat.Reply = FakeModel.SearchThen("sneak attack", result =>
        {
            toolResult = result;
            return FakeModel.Json(new { supported = false });
        });

        var reply = await AskAsync(factory, "sneak attack");

        Assert.StartsWith(RulesToolGateway.FailurePrefix, toolResult);
        Assert.Equal("no_reliable_answer", reply.GetProperty("status").GetString());
        Assert.Contains("échoué", reply.GetProperty("notice").GetString());
    }

    [Fact]
    public async Task An_unavailable_tool_falls_back_to_the_passages()
    {
        using var factory = await SeededAsync(new ApiFactory
        {
            Services_ = services =>
            {
                services.RemoveAll<RulesToolGateway>();
                services.AddSingleton(provider => new RulesToolGateway(
                    provider.GetRequiredService<IServiceScopeFactory>(), provider.GetRequiredService<ILoggerFactory>())
                {
                    BeforeConnect = () => throw new InvalidOperationException("MCP down"),
                });
            },
        }.WithModel());

        var reply = await AskAsync(factory, "sneak attack");

        Assert.Equal("passages", reply.GetProperty("status").GetString());
        Assert.Contains("indisponible", reply.GetProperty("notice").GetString());
        Assert.Empty(factory.Chat.Requests);
    }

    [Fact]
    public async Task Too_many_searches_stop_the_turn_and_show_the_passages()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Chat.Reply = _ => FakeModel.Search("sneak attack");

        var reply = await AskAsync(factory, "sneak attack");

        Assert.Equal("passages", reply.GetProperty("status").GetString());
        Assert.Contains("limite", reply.GetProperty("notice").GetString());
        Assert.InRange(factory.Chat.Requests.Count, 2, RulesAgent.MaxToolRounds + 1);
    }

    [Fact]
    public async Task An_answer_at_the_search_limit_is_kept_with_a_notice()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Chat.Reply = messages => messages.Count(m => m.Role == ChatRole.Tool) < RulesAgent.MaxToolRounds
            ? FakeModel.Search("sneak attack")
            : FakeModel.Json(new { supported = true, passageIds = new[] { "P1" }, text = "Voici." });

        var reply = await AskAsync(factory, "sneak attack");

        Assert.Equal("answered", reply.GetProperty("status").GetString());
        Assert.Contains("limite", reply.GetProperty("notice").GetString());
    }

    [Fact]
    public async Task Malformed_tool_calls_fall_back_to_the_passages()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Chat.Reply = _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent(Guid.NewGuid().ToString("N"), RulesToolGateway.SearchToolName, new Dictionary<string, object?>())]));

        var reply = await AskAsync(factory, "sneak attack");

        Assert.Equal("passages", reply.GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_slow_model_times_out_and_shows_the_passages()
    {
        var factory = new ApiFactory().WithModel();
        factory.Settings["Model:TurnTimeoutSeconds"] = "1";
        using var seeded = await SeededAsync(factory);
        seeded.Chat.Delay = ct => Task.Delay(Timeout.Infinite, ct);

        var reply = await AskAsync(seeded, "sneak attack");

        Assert.Equal("passages", reply.GetProperty("status").GetString());
        Assert.Contains("temps imparti", reply.GetProperty("notice").GetString());
    }

    [Fact]
    public async Task An_answer_without_any_search_is_not_trusted()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Chat.Reply = _ => FakeModel.Json(new { supported = true, passageIds = new[] { "P1" }, text = "De mémoire." });

        var reply = await AskAsync(factory, "sneak attack");

        Assert.Equal("passages", reply.GetProperty("status").GetString());
        Assert.Contains("n'a pas cherché", reply.GetProperty("notice").GetString());
    }

    private static async Task<ApiFactory> SeededAsync(ApiFactory factory)
    {
        factory.Search.Indexed["s"] = new SearchSection("s", BookId, 7, "Combat", Rule);
        await factory.WithScopeAsync(async p =>
        {
            var db = p.GetRequiredService<MerlAInDbContext>();
            db.Books.Add(new Book { Id = BookId, Sha256 = "y", FileName = "a.pdf", Title = "Core Rules", Language = "en", Status = BookStatus.Ready });
            await db.SaveChangesAsync();
            return true;
        });
        return factory;
    }

    private static async Task<Guid> NewThreadAsync(HttpClient client) =>
        (await (await client.PostAsync("/api/v1/threads", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

    private static async Task<JsonElement> SendAsync(HttpClient client, Guid thread, string text)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/threads/{thread}/messages", new { text });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reply").GetProperty("answer");
    }

    private static async Task<JsonElement> AskAsync(ApiFactory factory, string question)
    {
        var client = await factory.SignedInClientAsync();
        return await SendAsync(client, await NewThreadAsync(client), question);
    }
}
