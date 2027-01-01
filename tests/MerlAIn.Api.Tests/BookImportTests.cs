using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MerlAIn.Api.Books;
using MerlAIn.Api.Data;
using MerlAIn.Api.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace MerlAIn.Api.Tests;

public class BookImportTests
{
    private const string PageOne = "Attaque furtive\nUn voleur inflige des degats bonus dans le dos de la cible.";
    private const string PageTwo = "Repos\nLe repos court rend des points de vie pour tous les heros.";

    [Fact]
    public async Task Upload_imports_indexes_and_serves_the_original_file()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var bytes = Pdfs.Make(PageOne, PageTwo);

        var upload = await client.PostAsync("/api/v1/books", Pdfs.Upload(bytes));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var id = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var book = await WaitForAsync(client, id, "Ready");
        Assert.Equal(2, book.GetProperty("processedPages").GetInt32());
        Assert.Equal("fr", book.GetProperty("language").GetString());
        Assert.False(book.GetProperty("metadataConfirmed").GetBoolean());
        Assert.Equal([1, 2], factory.Search.Indexed.Values.Select(s => s.Page).Distinct().Order());

        var metadata = await client.PostAsJsonAsync($"/api/v1/books/{id}/metadata", new { title = "Manuel", game = "Brume", edition = "1", language = "en" });
        Assert.True((await metadata.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("metadataConfirmed").GetBoolean());

        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/books/{id}/file");
        request.Headers.Range = new(0, 3);
        var file = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, file.StatusCode);
        Assert.Equal("%PDF", await file.Content.ReadAsStringAsync());

        var again = await client.PostAsync("/api/v1/books", Pdfs.Upload(bytes, "copie.pdf"));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Theory]
    [InlineData("not-a-pdf", HttpStatusCode.UnprocessableEntity)]
    [InlineData("encrypted", HttpStatusCode.UnprocessableEntity)]
    [InlineData("damaged", HttpStatusCode.UnprocessableEntity)]
    [InlineData("oversized", HttpStatusCode.RequestEntityTooLarge)]
    public async Task Rejected_files_are_not_stored(string kind, HttpStatusCode expected)
    {
        using var factory = new ApiFactory();
        factory.Settings["Import:MaxFileMegabytes"] = "1";
        var client = await factory.SignedInClientAsync();
        var bytes = kind switch
        {
            "not-a-pdf" => "hello"u8.ToArray(),
            "encrypted" => Pdfs.Encrypted(),
            "damaged" => "%PDF-1.7\ngarbage"u8.ToArray(),
            _ => new byte[2 * 1024 * 1024],
        };

        var upload = await client.PostAsync("/api/v1/books", Pdfs.Upload(bytes));

        Assert.Equal(expected, upload.StatusCode);
        Assert.Empty(factory.Files.Objects);
    }

    [Fact]
    public async Task Only_scanned_pages_go_through_ocr_unless_forced()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();

        var id = await UploadAsync(client, Pdfs.Make(PageOne, ""));
        await WaitForAsync(client, id, "Ready");

        Assert.Equal(1, factory.Ocr.Calls);
        Assert.Contains(factory.Search.Indexed.Values, s => s.Page == 2 && s.Text.Contains("numérisée"));

        var retry = await client.PostAsJsonAsync($"/api/v1/books/{id}/retry", new { forceOcr = true });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        await WaitForAsync(client, id, "Ready");
        Assert.Equal(3, factory.Ocr.Calls);
    }

    [Fact]
    public async Task A_scanned_page_without_tesseract_is_reported()
    {
        using var factory = new ApiFactory();
        factory.Ocr.Read = () => throw new InvalidOperationException("Tesseract n'est pas installé.");
        var client = await factory.SignedInClientAsync();

        var partial = await WaitForAsync(client, await UploadAsync(client, Pdfs.Make(PageOne, "")), "Partial");
        Assert.Contains("2", partial.GetProperty("error").GetString());

        var failed = await WaitForAsync(client, await UploadAsync(client, Pdfs.Make("")), "Failed");
        Assert.Contains("Tesseract", failed.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Import_logs_report_ocr_pages_and_failures()
    {
        using var factory = new ApiFactory();
        factory.Ocr.Read = () => throw new InvalidOperationException("Tesseract n'est pas installé.");
        var client = await factory.SignedInClientAsync();
        var id = await UploadAsync(client, Pdfs.Make(PageOne, ""));
        await WaitForAsync(client, id, "Partial");

        factory.Ocr.Read = () => "Texte reconnu sur la page numérisée.";
        (await client.PostAsJsonAsync($"/api/v1/books/{id}/retry", new { forceOcr = false })).EnsureSuccessStatusCode();
        await WaitForAsync(client, id, "Ready");

        var logs = (await client.GetFromJsonAsync<JsonElement>($"/api/v1/books/{id}/logs")).EnumerateArray()
            .Select(e => (
                Level: e.GetProperty("level").GetString(),
                Page: e.GetProperty("pageNumber").ValueKind == JsonValueKind.Null ? (int?)null : e.GetProperty("pageNumber").GetInt32(),
                Message: e.GetProperty("message").GetString()!))
            .ToList();
        Assert.Contains(logs, l => l is { Level: "Error", Page: 2 } && l.Message.Contains("Tesseract"));
        Assert.Contains(logs, l => l.Message.StartsWith("Nouvel essai demandé", StringComparison.Ordinal));
        Assert.Contains(logs, l => l is { Level: "Info", Page: 2, Message: "Page lue par OCR." });
        Assert.DoesNotContain(logs, l => l is { Page: 1 });

        var missing = await client.GetAsync($"/api/v1/books/{Guid.NewGuid()}/logs");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Failed_pages_can_be_retried_without_redoing_the_others()
    {
        var extractor = new ScriptedExtractor { FailPage = 2 };
        using var factory = WithExtractor(extractor);
        var client = await factory.SignedInClientAsync();

        var id = await UploadAsync(client, Pdfs.Make(PageOne, PageTwo, PageOne + " fin"));
        await WaitForAsync(client, id, "Partial");

        extractor.FailPage = 0;
        extractor.Calls.Clear();
        var retry = await client.PostAsJsonAsync($"/api/v1/books/{id}/retry", new { forceOcr = false });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);

        await WaitForAsync(client, id, "Ready");
        Assert.Equal([2], extractor.Calls);
    }

    [Fact]
    public async Task An_interrupted_import_resumes_after_a_restart()
    {
        var extractor = new ScriptedExtractor();
        using var factory = WithExtractor(extractor, runWorker: false);
        var client = await factory.SignedInClientAsync();
        var id = await UploadAsync(client, Pdfs.Make(PageOne, PageTwo));
        await factory.WithScopeAsync(async p =>
        {
            var db = p.GetRequiredService<MerlAInDbContext>();
            var book = await db.Books.SingleAsync();
            book.Status = BookStatus.Processing;
            db.BookPages.Add(new BookPage { BookId = id, PageNumber = 1, Text = "déjà lu" });
            await db.SaveChangesAsync();
            return true;
        });

        var worker = new InProcessImportConsumer(
            new InProcessBookImportQueue(),
            factory.Services.GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<InProcessImportConsumer>.Instance);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            await WaitForAsync(client, id, "Ready");
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        Assert.Equal([2], extractor.Calls);
        // Page 1 was saved but never indexed before the stop.
        Assert.Equal([1, 2], factory.Search.Indexed.Values.Select(s => s.Page).Distinct().Order());
    }

    [Fact]
    public async Task Forced_ocr_replaces_old_passages_and_keeps_the_text_it_cannot_read_again()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var id = await UploadAsync(client, Pdfs.Make(PageOne, PageTwo));
        await WaitForAsync(client, id, "Ready");
        var stale = new SearchSection($"{id:N}-1-9", id, 1, "", "ancien passage");
        factory.Search.Indexed[stale.Id] = stale;

        factory.Ocr.Read = () => factory.Ocr.Calls == 1 ? "Texte relu." : throw new InvalidOperationException("illisible");
        (await client.PostAsJsonAsync($"/api/v1/books/{id}/retry", new { forceOcr = true })).EnsureSuccessStatusCode();
        var book = await WaitForAsync(client, id, "Ready");

        Assert.Equal(2, book.GetProperty("processedPages").GetInt32());
        Assert.Equal(["Texte relu."], factory.Search.Indexed.Values.Where(s => s.Page == 1).Select(s => s.Text));
        Assert.Contains(factory.Search.Indexed.Values, s => s.Page == 2 && s.Text.Contains("Repos"));
        var pages = await factory.WithScopeAsync(p => p.GetRequiredService<MerlAInDbContext>().BookPages.OrderBy(b => b.PageNumber).ToListAsync());
        Assert.All(pages, p => Assert.False(p.Failed || p.Outdated));
        Assert.Contains("Repos", pages[1].Text);
    }

    [Fact]
    public async Task A_failed_reindex_keeps_the_previous_passages()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();
        var id = await UploadAsync(client, Pdfs.Make(PageOne));
        await WaitForAsync(client, id, "Ready");
        var before = factory.Search.Indexed.Keys.ToList();

        factory.Search.Fails = true;
        var reindex = await client.PostAsync($"/api/v1/books/{id}/reindex", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, reindex.StatusCode);
        Assert.Equal(before, factory.Search.Indexed.Keys);
    }

    private static ApiFactory WithExtractor(ScriptedExtractor extractor, bool runWorker = true) => new()
    {
        Services_ = services =>
        {
            services.RemoveAll<IPageTextExtractor>();
            services.AddSingleton<IPageTextExtractor>(extractor);
            if (!runWorker)
            {
                services.RemoveAll<IHostedService>();
            }
        },
    };

    private static async Task<Guid> UploadAsync(HttpClient client, byte[] bytes)
    {
        var upload = await client.PostAsync("/api/v1/books", Pdfs.Upload(bytes));
        upload.EnsureSuccessStatusCode();
        return (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> WaitForAsync(HttpClient client, Guid id, string status)
    {
        JsonElement book = default;
        for (var i = 0; i < 100; i++)
        {
            book = await client.GetFromJsonAsync<JsonElement>($"/api/v1/books/{id}");
            if (book.GetProperty("status").GetString() == status)
            {
                return book;
            }

            await Task.Delay(100);
        }

        Assert.Fail($"Expected {status}, got {book}");
        return book;
    }

    private sealed class ScriptedExtractor : IPageTextExtractor
    {
        public int FailPage { get; set; }
        public List<int> Calls { get; } = [];

        public Task<string> ExtractAsync(PageInput page, bool forceOcr, CancellationToken ct = default)
        {
            Calls.Add(page.PageNumber);
            return page.PageNumber == FailPage
                ? throw new InvalidOperationException("page illisible")
                : Task.FromResult($"## Page {page.PageNumber}\n\nTexte de la page {page.PageNumber}.");
        }
    }
}
