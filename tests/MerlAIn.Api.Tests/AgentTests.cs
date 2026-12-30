using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MerlAIn.Api.Agent;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace MerlAIn.Api.Tests;

/// <summary>Agent loop over the real local MCP server process.</summary>
public class AgentTests
{
    [Fact]
    public async Task The_agent_searches_cites_and_resumes_its_session()
    {
        using var factory = new ApiFactory();
        factory.Chat.Reply = CallSearchThenEcho("attaque furtive");
        var client = await factory.SignedInClientAsync();
        var thread = await NewThreadAsync(client, "/api/agent/threads");

        var first = await SendAsync(client, thread, "Comment réussir une attaque furtive ?");
        Assert.Contains("combat.md § Attaque furtive", first.GetProperty("reply").GetString());
        Assert.Equal(0, first.GetProperty("toolErrors").GetArrayLength());

        factory.Chat.Requests.Clear();
        await SendAsync(client, thread, "Et pour les elfes ?");
        Assert.Contains(factory.Chat.Requests[0], m => m.Role == ChatRole.User && m.Text.Contains("furtive"));

        var history = await client.GetFromJsonAsync<JsonElement>($"/api/agent/threads/{thread}");
        Assert.Equal(4, history.GetArrayLength());

        // Chat and agent conversations stay separate.
        var chat = await client.PostAsJsonAsync($"/api/threads/{thread}/messages", new { text = "bonjour" });
        Assert.Equal(HttpStatusCode.NotFound, chat.StatusCode);
    }

    [Fact]
    public async Task A_question_outside_the_corpus_reports_no_evidence()
    {
        using var factory = new ApiFactory();
        factory.Chat.Reply = CallSearchThenEcho("prix potion invisibilité");
        var client = await factory.SignedInClientAsync();

        var reply = await SendAsync(client, await NewThreadAsync(client, "/api/agent/threads"), "Combien coûte une potion ?");

        Assert.Contains(SyntheticRulesTools.NoEvidence, reply.GetProperty("reply").GetString());
    }

    [Fact]
    public async Task A_failing_search_is_reported_not_treated_as_empty()
    {
        using var factory = WithGateway(new RulesToolGateway(NullLogger<RulesToolGateway>.Instance)
        {
            ServerEnvironment = new() { ["MERLAIN_CORPUS_DIR"] = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")) },
        });
        factory.Chat.Reply = CallSearchThenEcho("attaque furtive");
        var client = await factory.SignedInClientAsync();

        var reply = await SendAsync(client, await NewThreadAsync(client, "/api/agent/threads"), "attaque furtive ?");

        Assert.StartsWith(RulesToolGateway.FailurePrefix, reply.GetProperty("reply").GetString());
        Assert.Equal(1, reply.GetProperty("toolErrors").GetArrayLength());
    }

    [Fact]
    public async Task An_unavailable_tool_stops_the_turn()
    {
        using var factory = WithGateway(new RulesToolGateway(NullLogger<RulesToolGateway>.Instance)
        {
            ServerArguments = ["missing-server.dll"],
        });
        var client = await factory.SignedInClientAsync();
        var thread = await NewThreadAsync(client, "/api/agent/threads");

        var response = await client.PostAsJsonAsync($"/api/agent/threads/{thread}/messages", new { text = "attaque" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Empty(factory.Chat.Requests);
    }

    /// <summary>First call asks for the tool, then the reply echoes what the tool returned.</summary>
    private static Func<IReadOnlyList<ChatMessage>, ChatResponse> CallSearchThenEcho(string query) => messages =>
    {
        var last = messages[^1];
        if (last.Contents.OfType<FunctionResultContent>().FirstOrDefault() is { } result)
        {
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, result.Result?.ToString()));
        }

        return new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent(Guid.NewGuid().ToString("N"), SyntheticRulesTools.SearchToolName, new Dictionary<string, object?> { ["query"] = query })]));
    };

    private static ApiFactory WithGateway(RulesToolGateway gateway) => new()
    {
        Services_ = services =>
        {
            services.RemoveAll<RulesToolGateway>();
            services.AddSingleton(gateway);
        },
    };

    private static async Task<Guid> NewThreadAsync(HttpClient client, string route) =>
        (await (await client.PostAsync(route, null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

    private static async Task<JsonElement> SendAsync(HttpClient client, Guid thread, string text)
    {
        var response = await client.PostAsJsonAsync($"/api/agent/threads/{thread}/messages", new { text });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
