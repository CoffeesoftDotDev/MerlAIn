using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MerlAIn.Api.Books;
using MerlAIn.Api.Data;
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

        var upload = await client.PostAsync("/api/books", Pdfs.Upload(bytes));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var id = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var book = await WaitForAsync(client, id, "Ready");
        Assert.Equal(2, book.GetProperty("processedPages").GetInt32());
        Assert.Equal("fr", book.GetProperty("language").GetString());
        Assert.False(book.GetProperty("metadataConfirmed").GetBoolean());
        Assert.Equal([1, 2], factory.Search.Indexed.Values.Select(s => s.Page).Distinct().Order());

        var metadata = await client.PostAsJsonAsync($"/api/books/{id}/metadata", new { title = "Manuel", game = "Brume", edition = "1", language = "en" });
        Assert.True((await metadata.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("metadataConfirmed").GetBoolean());

        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/books/{id}/file");
        request.Headers.Range = new(0, 3);
        var file = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, file.StatusCode);
        Assert.Equal("%PDF", await file.Content.ReadAsStringAsync());

        var again = await client.PostAsync("/api/books", Pdfs.Upload(bytes, "copie.pdf"));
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

        var upload = await client.PostAsync("/api/books", Pdfs.Upload(bytes));

        Assert.Equal(expected, upload.StatusCode);
        Assert.Empty(factory.Files.Objects);
    }

    [Fact]
    public async Task A_scanned_page_without_ocr_service_is_reported()
    {
        using var factory = new ApiFactory();
        var client = await factory.SignedInClientAsync();

        var id = await UploadAsync(client, Pdfs.Make(PageOne, ""));
        var book = await WaitForAsync(client, id, "Partial");

        Assert.Contains("2", book.GetProperty("error").GetString());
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
        var retry = await client.PostAsJsonAsync($"/api/books/{id}/retry", new { forceOcr = false });
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);

        await WaitForAsync(client, id, "Ready");
        Assert.Equal([2], extractor.Calls);
    }

    [Fact]
    public async Task An_unavailable_extractor_stops_the_import_and_retry_resumes_it()
    {
        var extractor = new ScriptedExtractor { UnavailableFromPage = 2 };
        using var factory = WithExtractor(extractor);
        var client = await factory.SignedInClientAsync();

        var id = await UploadAsync(client, Pdfs.Make(PageOne, PageTwo));
        var book = await WaitForAsync(client, id, "Failed");
        Assert.Contains("Relancez", book.GetProperty("error").GetString());

        extractor.UnavailableFromPage = 0;
        extractor.Calls.Clear();
        await client.PostAsJsonAsync($"/api/books/{id}/retry", new { forceOcr = false });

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

        var worker = new BookImportWorker(
            new BookImportQueue(),
            factory.Services.GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<BookImportWorker>.Instance);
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
        var upload = await client.PostAsync("/api/books", Pdfs.Upload(bytes));
        upload.EnsureSuccessStatusCode();
        return (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> WaitForAsync(HttpClient client, Guid id, string status)
    {
        JsonElement book = default;
        for (var i = 0; i < 100; i++)
        {
            book = await client.GetFromJsonAsync<JsonElement>($"/api/books/{id}");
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
        public int UnavailableFromPage { get; set; }
        public List<int> Calls { get; } = [];

        public Task<string> ExtractAsync(PageInput page, bool forceOcr, CancellationToken ct = default)
        {
            Calls.Add(page.PageNumber);
            if (UnavailableFromPage > 0 && page.PageNumber >= UnavailableFromPage)
            {
                throw new ExtractorUnavailableException("docling ne répond pas.");
            }

            return page.PageNumber == FailPage
                ? throw new InvalidOperationException("page illisible")
                : Task.FromResult($"## Page {page.PageNumber}\n\nTexte de la page {page.PageNumber}.");
        }
    }
}
