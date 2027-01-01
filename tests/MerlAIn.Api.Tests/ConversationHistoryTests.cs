using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MerlAIn.Api.Answers;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MerlAIn.Api.Tests;

/// <summary>Conversations kept 30 days, encrypted per account (ADR 0012, FR-GRM-017).</summary>
public class ConversationHistoryTests
{
    [Fact]
    public async Task Conversations_belong_to_the_account_and_survive_sign_out_and_restart()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var thread = await NewThreadAsync(client);
        await SendAsync(client, thread, "Comment fonctionne l'Espoir ?");
        var messages = await client.GetStringAsync($"/api/v1/threads/{thread}");

        (await client.PostAsync("/api/v1/auth/logout", null)).EnsureSuccessStatusCode();
        var otherSession = await factory.SignedInClientAsync();

        var listed = await otherSession.GetFromJsonAsync<JsonElement>("/api/v1/threads");
        Assert.Equal(thread, listed[0].GetProperty("id").GetGuid());
        Assert.Equal("Comment fonctionne l'Espoir ?", listed[0].GetProperty("title").GetString());
        Assert.Equal(messages, await otherSession.GetStringAsync($"/api/v1/threads/{thread}"));

        // A second host on the same database and keys stands for a restart.
        using var restarted = factory.WithWebHostBuilder(_ => { });
        var afterRestart = Client(restarted, otherSession);
        Assert.Equal(messages, await afterRestart.GetStringAsync($"/api/v1/threads/{thread}"));
        await SendAsync(afterRestart, thread, "Et ensuite ?");
        Assert.Equal(4, (await afterRestart.GetFromJsonAsync<JsonElement>($"/api/v1/threads/{thread}")).GetArrayLength());
    }

    [Fact]
    public async Task A_conversation_is_kept_30_days_after_its_last_exchange_then_purged()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var resumed = await NewThreadAsync(client);
        await SendAsync(client, resumed, "Première question ?");
        var empty = await NewThreadAsync(client);

        factory.Clock.Now = factory.Clock.Now.AddDays(29);
        client = await factory.SignedInClientAsync();
        Assert.Equal(2, (await client.GetFromJsonAsync<JsonElement>("/api/v1/threads")).GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/threads/{empty}")).StatusCode);
        await SendAsync(client, resumed, "Une reprise ?");

        factory.Clock.Now = factory.Clock.Now.AddDays(1).AddMinutes(1);
        client = await factory.SignedInClientAsync();
        var listed = await client.GetFromJsonAsync<JsonElement>("/api/v1/threads");
        Assert.Equal([resumed], listed.EnumerateArray().Select(t => t.GetProperty("id").GetGuid()));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/threads/{empty}")).StatusCode);
        var post = await client.PostAsJsonAsync($"/api/v1/threads/{empty}/messages", new { text = "Trop tard ?" });
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        await PurgeAsync(factory);
        Assert.Equal((1, 4), await CountAsync(factory));

        factory.Clock.Now = factory.Clock.Now.AddDays(29);
        await PurgeAsync(factory);
        Assert.Equal((0, 0), await CountAsync(factory));
    }

    [Fact]
    public async Task Expired_conversations_are_purged_when_the_application_starts()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        await SendAsync(client, await NewThreadAsync(client), "Une question ?");

        factory.Clock.Now = factory.Clock.Now.AddDays(31);
        using var restarted = factory.WithWebHostBuilder(_ => { });
        restarted.CreateClient();

        for (var attempt = 0; attempt < 100 && await CountAsync(factory) != (0, 0); attempt++)
        {
            await Task.Delay(50);
        }

        Assert.Equal((0, 0), await CountAsync(factory));
    }

    [Fact]
    public async Task No_title_question_answer_or_quote_is_stored_in_clear()
    {
        using var factory = new ApiFactory().WithModel();
        var bookId = Guid.NewGuid();
        factory.Search.Indexed["s"] = new SearchSection("s", bookId, 3, "ZQXHEADING", "ZQXQUOTE sneak attack deals two extra dice.");
        await factory.WithScopeAsync(async provider =>
        {
            var db = provider.GetRequiredService<MerlAInDbContext>();
            db.Books.Add(new Book { Id = bookId, Sha256 = "z", FileName = "z.pdf", Title = "ZQXBOOK", Status = BookStatus.Ready });
            return await db.SaveChangesAsync();
        });
        factory.Chat.Reply = FakeModel.SearchThen("sneak attack", _ =>
            FakeModel.Json(new { supported = true, passageIds = new[] { "P1" }, text = "ZQXINTERP" }));
        var client = await factory.SignedInClientAsync();
        var thread = await NewThreadAsync(client);
        await SendAsync(client, thread, "ZQXQUESTION sneak attack ?");

        string[] secrets = ["ZQXQUESTION", "ZQXINTERP", "ZQXQUOTE", "ZQXHEADING", "ZQXBOOK"];
        var stored = await factory.WithScopeAsync(StoredTextAsync);
        Assert.All(secrets, secret => Assert.DoesNotContain(secret, stored));

        // The same words do come back to the account, so the check above is not vacuous.
        var shown = await client.GetStringAsync($"/api/v1/threads/{thread}")
            + await client.GetStringAsync("/api/v1/threads");
        Assert.All(secrets, secret => Assert.Contains(secret, shown));
    }

    [Fact]
    public async Task Another_account_can_neither_open_nor_decrypt_a_conversation()
    {
        using var factory = new ApiFactory();
        var owner = await factory.SignedInClientAsync();
        var thread = await NewThreadAsync(owner);
        await SendAsync(owner, thread, "Une question ?");

        // Setup only creates one account; the second one is written directly, with the same password.
        var (ownerId, otherId) = await factory.WithScopeAsync(async provider =>
        {
            var db = provider.GetRequiredService<MerlAInDbContext>();
            var first = await db.Accounts.SingleAsync();
            var second = new Account
            {
                Id = Guid.NewGuid(),
                Provider = first.Provider,
                Subject = "autre",
                Username = "autre",
                PasswordHash = first.PasswordHash,
                CreatedAt = first.CreatedAt,
            };
            db.Accounts.Add(second);
            await db.SaveChangesAsync();
            return (first.Id, second.Id);
        });
        var other = await factory.SignedInClientAsync("autre");

        Assert.Equal(0, (await other.GetFromJsonAsync<JsonElement>("/api/v1/threads")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/threads/{thread}")).StatusCode);
        var post = await other.PostAsJsonAsync($"/api/v1/threads/{thread}/messages", new { text = "Et moi ?" });
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);

        var protection = factory.Services.GetRequiredService<IDataProtectionProvider>();
        var title = await factory.WithScopeAsync(p => p.GetRequiredService<MerlAInDbContext>().Conversations.Select(c => c.Title).SingleAsync());
        Assert.Equal("Une question ?", ConversationStore.Protector(protection, ownerId).Unprotect(title));
        Assert.Throws<CryptographicException>(() => ConversationStore.Protector(protection, otherId).Unprotect(title));
    }

    [Fact]
    public async Task Lost_keys_hide_conversations_without_server_errors()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var thread = await NewThreadAsync(client);
        await SendAsync(client, thread, "Une question ?");

        var otherKeys = Directory.CreateTempSubdirectory("merlain-keys-");
        try
        {
            using var restarted = factory.WithWebHostBuilder(b => b.UseSetting("DataProtection:KeysDirectory", otherKeys.FullName));
            var after = Client(restarted, client);

            Assert.Equal(0, (await after.GetFromJsonAsync<JsonElement>("/api/v1/threads")).GetArrayLength());
            Assert.Equal(HttpStatusCode.NotFound, (await after.GetAsync($"/api/v1/threads/{thread}")).StatusCode);
            var post = await after.PostAsJsonAsync($"/api/v1/threads/{thread}/messages", new { text = "Encore ?" });
            Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
            await SendAsync(after, await NewThreadAsync(after), "Nouvelle question ?");
            Assert.Equal(1, (await after.GetFromJsonAsync<JsonElement>("/api/v1/threads")).GetArrayLength());
        }
        finally
        {
            otherKeys.Delete(recursive: true);
        }
    }

    private static HttpClient Client(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> host, HttpClient signedIn)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", signedIn.DefaultRequestHeaders.GetValues("Cookie"));
        return client;
    }

    private static async Task<Guid> NewThreadAsync(HttpClient client) =>
        (await (await client.PostAsync("/api/v1/threads", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

    private static async Task SendAsync(HttpClient client, Guid thread, string text)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/threads/{thread}/messages", new { text });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static Task<int> PurgeAsync(ApiFactory factory) =>
        factory.WithScopeAsync(p => p.GetRequiredService<ConversationStore>().PurgeAsync(CancellationToken.None));

    private static Task<(int Conversations, int Messages)> CountAsync(ApiFactory factory) =>
        factory.WithScopeAsync(async provider =>
        {
            var db = provider.GetRequiredService<MerlAInDbContext>();
            return (await db.Conversations.CountAsync(), await db.ConversationMessages.CountAsync());
        });

    /// <summary>Every value of every column of the conversation tables, as the database holds it.</summary>
    private static async Task<string> StoredTextAsync(IServiceProvider provider)
    {
        var db = provider.GetRequiredService<MerlAInDbContext>();
        await db.Database.OpenConnectionAsync();
        var text = new StringBuilder();
        foreach (var table in new[] { "Conversations", "ConversationMessages" })
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"SELECT * FROM \"{table}\"";
            await using var reader = await command.ExecuteReaderAsync();
            var rows = 0;
            while (await reader.ReadAsync())
            {
                rows++;
                for (var column = 0; column < reader.FieldCount; column++)
                {
                    text.AppendLine(Convert.ToString(reader.GetValue(column), System.Globalization.CultureInfo.InvariantCulture));
                }
            }

            Assert.NotEqual(0, rows);
        }

        return text.ToString();
    }
}
