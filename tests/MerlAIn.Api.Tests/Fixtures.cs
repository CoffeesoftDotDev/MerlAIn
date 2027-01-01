using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MerlAIn.Api.Agent;
using MerlAIn.Api.Auth;
using MerlAIn.Api.Books;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace MerlAIn.Api.Tests;

internal sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string Password = "mot-de-passe-long";

    private readonly string _database = Path.Combine(Path.GetTempPath(), $"merlain-test-{Guid.NewGuid():N}.db");
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"merlain-test-keys-{Guid.NewGuid():N}");

    public FakeFileStore Files { get; } = new();
    public FakeSearch Search { get; } = new();
    public FakeChatClient Chat { get; } = new();
    public FakeOcr Ocr { get; } = new();
    public ManualClock Clock { get; } = new();

    public Dictionary<string, string> Settings { get; } = new()
    {
        ["Auth:AllowHttpLocalhost"] = "true",
        ["Model:Endpoint"] = "",
        ["Model:Name"] = "",
    };

    public Action<IServiceCollection>? Services_ { get; init; }

    public ApiFactory WithModel()
    {
        Settings["Model:Endpoint"] = "http://model.test/v1";
        Settings["Model:Name"] = "test-model";
        Settings["Model:ApiKey"] = "test-key";
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DataProtection:KeysDirectory", _keys);
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<MerlAInDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<MerlAInDbContext>>();
            services.AddDbContext<MerlAInDbContext>(o => o.UseSqlite($"Data Source={_database}"));
            services.RemoveAll<IBookFileStore>();
            services.AddSingleton<IBookFileStore>(Files);
            services.RemoveAll<ISectionSearch>();
            services.AddSingleton<ISectionSearch>(Search);
            services.RemoveAll<IChatClient>();
            services.AddSingleton<IChatClient>(Chat);
            services.RemoveAll<IOcrEngine>();
            services.AddSingleton<IOcrEngine>(Ocr);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            Services_?.Invoke(services);
        });
    }

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    /// <summary>Creates the account if needed and returns a client carrying a session cookie.</summary>
    public async Task<HttpClient> SignedInClientAsync(string username = "mj")
    {
        var token = await WithScopeAsync(async provider =>
        {
            var accounts = provider.GetRequiredService<AccountService>();
            if (!await accounts.AccountExistsAsync())
            {
                await accounts.SetupAsync("mj", Password);
            }

            return await accounts.SignInAsync(username, Password);
        });
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{SessionAuthenticationHandler.CookieName}={token}");
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        if (File.Exists(_database))
        {
            File.Delete(_database);
        }

        if (Directory.Exists(_keys))
        {
            Directory.Delete(_keys, recursive: true);
        }
    }
}

internal sealed class ManualClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class FakeFileStore : IBookFileStore
{
    public Dictionary<string, byte[]> Objects { get; } = [];

    public async Task SaveAsync(string key, string filePath, CancellationToken ct = default) =>
        Objects[key] = await File.ReadAllBytesAsync(filePath, ct);

    public Task SaveMultipartAsync(string key, string filePath, CancellationToken ct = default) =>
        SaveAsync(key, filePath, ct);

    public Task DownloadAsync(string key, string destinationPath, CancellationToken ct = default) =>
        File.WriteAllBytesAsync(destinationPath, Objects[key], ct);

    public Task DownloadRangeAsync(
        string key,
        long start,
        long end,
        string destinationPath,
        CancellationToken ct = default) =>
        File.WriteAllBytesAsync(
            destinationPath,
            Objects[key].Skip((int)start).Take((int)(end - start + 1)).ToArray(),
            ct);

    public Task<BookFileMetadata?> GetMetadataAsync(string key, CancellationToken ct = default) =>
        Task.FromResult<BookFileMetadata?>(
            Objects.TryGetValue(key, out var contents)
                ? new BookFileMetadata(contents.LongLength, "application/pdf", null, DateTime.UtcNow)
                : null);

    public Task<bool> BucketExistsAsync(CancellationToken ct = default) => Task.FromResult(true);

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        Objects.Remove(key);
        return Task.CompletedTask;
    }

    public Task<BookFilePage> ListAsync(
        string? prefix = null,
        string? continuationToken = null,
        int maxKeys = 1000,
        CancellationToken ct = default)
    {
        var matches = Objects.Keys
            .Where(key => (prefix is null || key.StartsWith(prefix, StringComparison.Ordinal))
                && (continuationToken is null || string.CompareOrdinal(key, continuationToken) > 0))
            .Order(StringComparer.Ordinal)
            .Take(maxKeys + 1)
            .ToArray();
        var truncated = matches.Length > maxKeys;
        var page = matches.Take(maxKeys)
            .Select(key => new BookFileEntry(key, Objects[key].LongLength, null, DateTime.UtcNow))
            .ToArray();
        var next = truncated ? page[^1].Key : null;
        return Task.FromResult(new BookFilePage(page, truncated, next));
    }
}

internal sealed class FakeOcr : IOcrEngine
{
    public bool IsAvailable { get; set; } = true;

    public Func<string> Read { get; set; } = () => "Texte reconnu sur la page numérisée.";

    public int Calls { get; private set; }

    public Task<string> ReadAsync(byte[] singlePagePdf, CancellationToken ct = default)
    {
        Calls++;
        return Task.FromResult(Read());
    }
}

/// <summary>A page reader that holds the first call for a page until released, so a test can act meanwhile.</summary>
internal sealed class GatedExtractor(int blockPage = 0) : IPageTextExtractor
{
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _blocks = blockPage > 0 ? 1 : 0;

    public List<int> Calls { get; } = [];

    public Task Entered => _entered.Task;

    public void Release() => _release.TrySetResult();

    public async Task<string> ExtractAsync(PageInput page, bool forceOcr, CancellationToken ct = default)
    {
        lock (Calls)
        {
            Calls.Add(page.PageNumber);
        }

        if (page.PageNumber == blockPage && Interlocked.Exchange(ref _blocks, 0) == 1)
        {
            _entered.TrySetResult();
            await _release.Task.WaitAsync(ct);
        }

        return $"## Page {page.PageNumber}\n\nTexte de la page {page.PageNumber}.";
    }
}

internal sealed class FakeSearch : ISectionSearch
{
    public Dictionary<string, SearchSection> Indexed { get; } = [];

    /// <summary>Scripted results; when null, a naive word match over indexed sections.</summary>
    public Func<string, IReadOnlyList<SearchHit>>? Answer { get; set; }

    public List<string> Queries { get; } = [];

    public Task IndexAsync(IReadOnlyList<SearchSection> sections, CancellationToken ct = default)
    {
        lock (Indexed)
        {
            foreach (var section in sections)
            {
                Indexed[section.Id] = section;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>Makes indexing fail, as when the search engine is down.</summary>
    public bool Fails { get; set; }

    public Task ReplaceBookAsync(Guid bookId, IReadOnlyList<SearchSection> sections, CancellationToken ct = default)
    {
        if (Fails)
        {
            throw new SearchUnavailableException("La recherche ne répond pas.");
        }

        lock (Indexed)
        {
            foreach (var id in Indexed.Where(p => p.Value.BookId == bookId).Select(p => p.Key).ToList())
            {
                Indexed.Remove(id);
            }

            foreach (var section in sections)
            {
                Indexed[section.Id] = section;
            }
        }

        return Task.CompletedTask;
    }

    public Task<SearchResults> SearchAsync(string query, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default)
    {
        Queries.Add(query);
        var hits = Answer?.Invoke(query) ?? Indexed.Values
            .Where(s => query.Split(' ').Any(w => w.Length > 3 && s.Text.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .Select(s => new SearchHit(s, 0.9))
            .ToList();
        return Task.FromResult(new SearchResults([.. hits.Take(limit)], mode));
    }
}

/// <summary>An HTTP handler that answers from a function, for code that calls an engine or a sidecar.</summary>
internal sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(respond(request));
}

/// <summary>An HTTP client factory whose every client goes through one handler.</summary>
internal sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://search/") };
}

/// <summary>Scripted chat model that records every request.</summary>
internal sealed class FakeChatClient : IChatClient
{
    public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

    public Func<IReadOnlyList<ChatMessage>, ChatResponse> Reply { get; set; } =
        _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok"));

    /// <summary>Waits before answering, to simulate a slow provider.</summary>
    public Func<CancellationToken, Task>? Delay { get; set; }

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        Requests.Add(list);
        if (Delay is not null)
        {
            await Delay(cancellationToken);
        }

        var reply = Reply(list);
        // Like a real model, it cannot call a tool it was not offered: it has to answer.
        return options?.Tools is not { Count: > 0 } && reply.Messages.Any(m => m.Contents.OfType<FunctionCallContent>().Any())
            ? FakeModel.Json(new { supported = false })
            : reply;
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

/// <summary>Replies a fake model can give to the agent.</summary>
internal static class FakeModel
{
    /// <summary>Asks for the search tool first, then answers from what the tool returned.</summary>
    public static Func<IReadOnlyList<ChatMessage>, ChatResponse> SearchThen(string query, Func<string, ChatResponse> answer) =>
        messages => messages[^1].Contents.OfType<FunctionResultContent>().FirstOrDefault() is { } result
            ? answer(result.Result?.ToString() ?? "")
            : Search(query);

    public static ChatResponse Search(params string[] queries) => new(new ChatMessage(ChatRole.Assistant,
        [new FunctionCallContent(Guid.NewGuid().ToString("N"), RulesToolGateway.SearchToolName, new Dictionary<string, object?> { ["queries"] = queries })]));

    public static ChatResponse Json(object value) =>
        new(new ChatMessage(ChatRole.Assistant, JsonSerializer.Serialize(value, JsonSerializerOptions.Web)));
}

internal static class Pdfs
{
    /// <summary>A 1×1 PNG.</summary>
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    /// <summary>One page per string; an empty string makes an image-only page (needs OCR).</summary>
    public static byte[] Make(params string[] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var text in pages)
        {
            var page = builder.AddPage(PageSize.A4);
            if (text.Length == 0)
            {
                page.AddPng(Pixel, new PdfRectangle(50, 50, 500, 700));
                continue;
            }

            var y = 760;
            foreach (var line in text.Split('\n'))
            {
                page.AddText(line, 12, new PdfPoint(50, y), font);
                y -= 18;
            }
        }

        return builder.Build();
    }

    /// <summary>A minimal password-protected PDF (the password is not the empty one).</summary>
    public static byte[] Encrypted()
    {
        var zeros = new string('0', 64);
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>",
            $"<< /Filter /Standard /V 1 /R 2 /O <{zeros}> /U <{zeros}> /P -4 >>",
        ];
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        offsets.ForEach(o => pdf.Append($"{o:D10} 00000 n \n"));
        pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R /Encrypt 4 0 R /ID [<00112233445566778899aabbccddeeff><00112233445566778899aabbccddeeff>] >>\n");
        pdf.Append($"startxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    public static MultipartFormDataContent Upload(byte[] bytes, string name = "regles.pdf")
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent { { file, "file", name } };
    }
}
