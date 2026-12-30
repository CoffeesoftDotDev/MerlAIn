using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MerlAIn.Api.Agent;
using MerlAIn.Api.Answers;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace MerlAIn.Api.Tests;

public class AnswerTests
{
    private static readonly Guid BookId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private const string Rule = "A sneak attack deals two extra dice. It needs an ally next to the target.";

    [Fact]
    public async Task A_supported_answer_quotes_the_book_and_cites_the_page_first()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = _ => [Hit(9, "Other rule text here.", 0.95), Hit(4, Rule, 0.9)];
        factory.Chat.Reply = FakeModel.SearchThen("sneak attack", _ => FakeModel.Json(new
        {
            supported = true,
            passageIds = new[] { "P2", "P1" },
            quote = "A sneak attack deals two extra dice.",
            form = "number",
            headline = "+2 dés",
            items = new[] { new { label = "Condition", value = "un allié au contact" } },
            text = "L'attaque furtive ajoute deux dés.",
        }));

        var reply = await AskAsync(factory, "Combien de dégâts fait une attaque furtive ?");

        Assert.Equal("answered", reply.GetProperty("status").GetString());
        Assert.Equal("number", reply.GetProperty("form").GetProperty("kind").GetString());
        Assert.Equal("A sneak attack deals two extra dice.", reply.GetProperty("quote").GetProperty("excerpt").GetString());
        Assert.Equal(4, reply.GetProperty("citations")[0].GetProperty("page").GetInt32());
        Assert.Equal(9, reply.GetProperty("citations")[1].GetProperty("page").GetInt32());
    }

    [Fact]
    public async Task An_invented_quote_is_replaced_by_the_passage_itself()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = _ => [Hit(4, Rule, 0.9)];
        factory.Chat.Reply = FakeModel.SearchThen("sneak attack", _ => FakeModel.Json(new
        {
            supported = true,
            passageIds = new[] { "P1" },
            quote = "Sneak attacks deal ten dice.",
            form = "none",
            text = "Deux dés.",
        }));

        var reply = await AskAsync(factory, "sneak attack");

        Assert.Equal(Rule, reply.GetProperty("quote").GetProperty("excerpt").GetString());
        Assert.Equal(JsonValueKind.Null, reply.GetProperty("form").ValueKind);
    }

    [Fact]
    public async Task Weak_matches_are_hidden_from_the_model_and_give_no_reliable_answer()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = _ => [Hit(4, Rule, 0.1)];
        var toolResult = "";
        factory.Chat.Reply = FakeModel.SearchThen("capitale", result =>
        {
            toolResult = result;
            return FakeModel.Json(new { supported = false });
        });

        var reply = await AskAsync(factory, "Quelle est la capitale ?");

        Assert.Equal("no_reliable_answer", reply.GetProperty("status").GetString());
        Assert.DoesNotContain("sneak", toolResult);
    }

    [Fact]
    public async Task An_unsupported_interpretation_gives_no_reliable_answer()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = _ => [Hit(4, Rule, 0.9)];
        factory.Chat.Reply = FakeModel.SearchThen("sneak attack ships", _ => FakeModel.Json(new { supported = false }));

        var reply = await AskAsync(factory, "sneak attack on ships");

        Assert.Equal("no_reliable_answer", reply.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Without_a_model_the_passages_are_shown()
    {
        using var factory = await SeededAsync(new ApiFactory());
        factory.Search.Answer = _ => [Hit(4, Rule, 0.9)];

        var reply = await AskAsync(factory, "sneak attack");

        Assert.Equal("passages", reply.GetProperty("status").GetString());
        Assert.Equal(Rule, reply.GetProperty("quote").GetProperty("excerpt").GetString());
        Assert.Contains("Aucun fournisseur", reply.GetProperty("notice").GetString());
    }

    [Fact]
    public async Task A_provider_failure_keeps_the_passages_and_explains()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = _ => [Hit(4, Rule, 0.9)];
        factory.Chat.Reply = _ => throw new HttpRequestException("connection refused");

        var reply = await AskAsync(factory, "sneak attack");

        Assert.Equal("passages", reply.GetProperty("status").GetString());
        Assert.Contains("injoignable", reply.GetProperty("notice").GetString());
    }

    [Fact]
    public async Task A_follow_up_question_is_searched_with_the_previous_one()
    {
        using var factory = await SeededAsync(new ApiFactory());
        factory.Search.Answer = q => q.Contains("sneak") ? [Hit(4, Rule, 0.9)] : [];
        var client = await factory.SignedInClientAsync();
        var thread = (await (await client.PostAsync("/api/v1/threads", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        await client.PostAsJsonAsync($"/api/v1/threads/{thread}/messages", new { text = "sneak attack" });
        var second = await client.PostAsJsonAsync($"/api/v1/threads/{thread}/messages", new { text = "et pour un elfe ?" });
        var reply = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reply").GetProperty("answer");

        Assert.Equal("passages", reply.GetProperty("status").GetString());
        Assert.Equal("sneak attack et pour un elfe ?", factory.Search.Queries[^1]);

        var history = await client.GetFromJsonAsync<JsonElement>($"/api/v1/threads/{thread}");
        Assert.Equal(4, history.GetArrayLength());
        var threads = await client.GetFromJsonAsync<JsonElement>("/api/v1/threads");
        Assert.Equal("sneak attack", threads[0].GetProperty("title").GetString());
    }

    [Fact]
    public async Task Each_intent_keeps_its_passages_and_the_searches_are_listed()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        var potion = new SearchHit(new SearchSection("potion", BookId, 1, "Gear", "A potion costs three gold."), 0.6);
        factory.Search.Answer = q => q == "potion price" ? [potion] : [.. Enumerable.Range(1, 8).Select(p => Hit(p, Rule, 0.9))];
        var toolResult = "";
        factory.Chat.Reply = messages =>
        {
            if (messages[^1].Contents.OfType<FunctionResultContent>().FirstOrDefault() is not { } result)
            {
                return FakeModel.Search("sneak attack", " Sneak Attack ", "", "potion price");
            }

            toolResult = result.Result?.ToString() ?? "";
            return FakeModel.Json(new { supported = true, passageIds = new[] { "P2" }, text = "Trois pièces d'or." });
        };

        var reply = await AskAsync(factory, "Que fait une attaque furtive et combien coûte une potion ?");

        // Weaker than every other hit, and on an already cited page: still among the passages.
        Assert.Contains("three gold", toolResult);
        Assert.Equal("A potion costs three gold.", reply.GetProperty("quote").GetProperty("excerpt").GetString());
        Assert.Equal(["sneak attack", "potion price"], reply.GetProperty("searches").EnumerateArray().Select(s => s.GetString()!));
        Assert.Equal(["sneak attack", "potion price"], factory.Search.Queries);
    }

    [Fact]
    public async Task Only_four_intents_are_searched()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = q => [.. Enumerable.Range(1, 3).Select(p => Hit(q[^1] * 10 + p, Rule, 0.9))];
        var toolResult = "";
        factory.Chat.Reply = messages =>
        {
            if (messages[^1].Contents.OfType<FunctionResultContent>().FirstOrDefault() is not { } result)
            {
                return FakeModel.Search("intent 1", "intent 2", "intent 3", "intent 4", "intent 5");
            }

            toolResult = result.Result?.ToString() ?? "";
            return FakeModel.Json(new { supported = true, passageIds = new[] { "P1" }, text = "Oui." });
        };

        await AskAsync(factory, "Cinq questions en une.");

        Assert.Equal(["intent 1", "intent 2", "intent 3", "intent 4"], factory.Search.Queries.Order());
        // Twelve hits for four intents, cut to the budget of ten.
        Assert.Contains("[P10]", toolResult);
        Assert.DoesNotContain("[P11]", toolResult);
    }

    [Fact]
    public async Task A_search_without_any_query_is_refused()
    {
        using var factory = await SeededAsync(new ApiFactory().WithModel());
        factory.Search.Answer = _ => [Hit(4, Rule, 0.9)];
        var toolResult = "";
        factory.Chat.Reply = messages =>
        {
            if (messages[^1].Contents.OfType<FunctionResultContent>().FirstOrDefault() is not { } result)
            {
                return FakeModel.Search(" ");
            }

            toolResult = result.Result?.ToString() ?? "";
            return FakeModel.Json(new { supported = false });
        };

        var reply = await AskAsync(factory, "sneak attack");

        Assert.StartsWith(RulesToolGateway.FailurePrefix, toolResult);
        Assert.Contains("n'a pas cherché", reply.GetProperty("notice").GetString());
        Assert.Equal(JsonValueKind.Null, reply.GetProperty("searches").ValueKind);
    }

    [Fact]
    public async Task Empty_questions_are_refused()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var thread = (await (await client.PostAsync("/api/v1/threads", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var response = await client.PostAsJsonAsync($"/api/v1/threads/{thread}/messages", new { text = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static SearchHit Hit(int page, string text, double score) =>
        new(new SearchSection($"{BookId:N}-{page}-0", BookId, page, "Rules", text), score);

    private static async Task<ApiFactory> SeededAsync(ApiFactory factory)
    {
        await factory.WithScopeAsync(async p =>
        {
            var db = p.GetRequiredService<MerlAInDbContext>();
            db.Books.Add(new Book { Id = BookId, Sha256 = "x", FileName = "a.pdf", Title = "Core Rules", Language = "en", Status = BookStatus.Ready });
            await db.SaveChangesAsync();
            return true;
        });
        return factory;
    }

    private static async Task<JsonElement> AskAsync(ApiFactory factory, string question)
    {
        var client = await factory.SignedInClientAsync();
        var thread = (await (await client.PostAsync("/api/v1/threads", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var response = await client.PostAsJsonAsync($"/api/v1/threads/{thread}/messages", new { text = question });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reply").GetProperty("answer");
    }
}
