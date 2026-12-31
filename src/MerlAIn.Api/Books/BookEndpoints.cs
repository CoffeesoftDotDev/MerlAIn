using System.Security.Cryptography;
using MerlAIn.Api.Data;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace MerlAIn.Api.Books;

public sealed record BookDto(
    Guid Id,
    string Title,
    string Game,
    string Edition,
    string Language,
    string FileName,
    long SizeBytes,
    int PageCount,
    int ProcessedPages,
    BookStatus Status,
    bool MetadataConfirmed,
    string? Error,
    string? IndexError)
{
    public static BookDto From(Book b) => new(
        b.Id, b.Title, b.Game, b.Edition, b.Language, b.FileName, b.SizeBytes,
        b.PageCount, b.ProcessedPages, b.Status, b.MetadataConfirmed, b.Error, b.IndexError);
}

/// <summary>Book upload, progress, metadata, retry, reindex and page consultation.</summary>
public static class BookEndpoints
{
    public sealed record MetadataRequest(string? Title, string? Game, string? Edition, string? Language);

    public sealed record RetryRequest(bool ForceOcr);

    public sealed record ImportLogDto(DateTime At, ImportLogLevel Level, int? PageNumber, string Message);

    public static void MapBookEndpoints(this IEndpointRouteBuilder app)
    {
        var books = app.MapGroup("/books").WithTags(ApiTags.Books);

        books.MapGet("", async (MerlAInDbContext db, CancellationToken ct) =>
                (await db.Books.OrderBy(b => b.CreatedAt).ToListAsync(ct)).Select(BookDto.From))
            .WithName("listBooks").WithSummary("Lists the imported books and their import progress.");

        books.MapGet("/{id:guid}", async (Guid id, MerlAInDbContext db, CancellationToken ct) =>
                await db.Books.FindAsync([id], ct) is { } book ? Results.Ok(BookDto.From(book)) : Results.NotFound())
            .WithName("getBook").WithSummary("Returns one book.")
            .Produces<BookDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        // The form is read by hand (size limits first), so the multipart body is described here.
        books.MapPost("", UploadAsync).DisableAntiforgery()
            .WithName("uploadBook").WithSummary("Uploads a PDF rulebook and queues its import.")
            .Produces<BookDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                operation.RequestBody = new OpenApiRequestBody
                {
                    Required = true,
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["multipart/form-data"] = new()
                        {
                            Schema = new OpenApiSchema
                            {
                                Type = JsonSchemaType.Object,
                                Properties = new Dictionary<string, IOpenApiSchema>
                                {
                                    ["file"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" },
                                    ["forceOcr"] = new OpenApiSchema { Type = JsonSchemaType.Boolean },
                                },
                                Required = new HashSet<string> { "file" },
                            },
                        },
                    },
                };
                return Task.CompletedTask;
            });

        books.MapPost("/{id:guid}/metadata", async (Guid id, MetadataRequest request, MerlAInDbContext db, CancellationToken ct) =>
        {
            var book = await db.Books.FindAsync([id], ct);
            if (book is null)
            {
                return Results.NotFound();
            }

            var language = (request.Language ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(request.Title) || language is not ("fr" or "en"))
            {
                return Results.Problem("Le titre et la langue (fr ou en) sont requis.", statusCode: StatusCodes.Status400BadRequest);
            }

            book.Title = request.Title.Trim();
            book.Game = (request.Game ?? "").Trim();
            book.Edition = (request.Edition ?? "").Trim();
            book.Language = language;
            book.MetadataConfirmed = true;
            await db.SaveChangesAsync(ct);
            return Results.Ok(BookDto.From(book));
        })
            .WithName("updateBookMetadata").WithSummary("Confirms the title, game, edition and language of a book.")
            .Produces<BookDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        books.MapGet("/{id:guid}/logs", async (Guid id, MerlAInDbContext db, CancellationToken ct) =>
        {
            if (!await db.Books.AnyAsync(b => b.Id == id, ct))
            {
                return Results.NotFound();
            }

            var entries = await db.ImportLogs.Where(l => l.BookId == id).OrderBy(l => l.Id).ToListAsync(ct);
            return Results.Ok(entries.Select(l => new ImportLogDto(l.At, l.Level, l.PageNumber, l.Message)));
        })
            .WithName("getBookImportLogs").WithSummary("Lists the import events of a book, oldest first.")
            .Produces<IReadOnlyList<ImportLogDto>>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        books.MapPost("/{id:guid}/retry", async (Guid id, RetryRequest request, MerlAInDbContext db, IBookImportQueue queue, IOptions<ImportOptions> options, TimeProvider clock, BookImporter importer, CancellationToken ct) =>
        {
            var book = await db.Books.FindAsync([id], ct);
            if (book is null)
            {
                return Results.NotFound();
            }

            if (book.Status is BookStatus.Queued or BookStatus.Processing)
            {
                return Results.Problem("L'import est déjà en cours.", statusCode: StatusCodes.Status409Conflict);
            }

            // Forced OCR reads every page again; a plain retry only redoes the failed ones.
            var pages = db.BookPages.Where(p => p.BookId == id);
            await pages.Where(p => p.Failed).ExecuteDeleteAsync(ct);
            await pages.ExecuteUpdateAsync(s => s.SetProperty(p => p.Outdated, request.ForceOcr), ct);
            book.ForceOcr = request.ForceOcr;
            book.Status = BookStatus.Queued;
            book.Error = null;
            book.LeaseOwner = null;
            book.LeaseExpiresAt = clock.GetUtcNow().UtcDateTime.AddSeconds(options.Value.RequeueAfterSeconds);
            book.ProcessedPages = await pages.CountAsync(p => !p.Outdated, ct);
            importer.Log(id, ImportLogLevel.Info, request.ForceOcr
                ? "Nouvel essai demandé : toutes les pages, avec OCR forcé."
                : "Nouvel essai demandé : pages en échec.");
            await db.SaveChangesAsync(ct);
            await HandOverAsync(queue, id);
            return Results.Ok(BookDto.From(book));
        })
            .WithName("retryBookImport").WithSummary("Imports failed pages again, or every page with forced OCR.")
            .Produces<BookDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        books.MapPost("/{id:guid}/reindex", async (Guid id, MerlAInDbContext db, BookImporter importer, CancellationToken ct) =>
        {
            var book = await db.Books.FindAsync([id], ct);
            if (book is null)
            {
                return Results.NotFound();
            }

            if (book.Status is BookStatus.Queued or BookStatus.Processing)
            {
                return Results.Problem("L'import est en cours.", statusCode: StatusCodes.Status409Conflict);
            }

            await importer.ReindexAsync(book, ct);
            return book.IndexError is null
                ? Results.Ok(BookDto.From(book))
                : Results.Problem(book.IndexError, statusCode: StatusCodes.Status503ServiceUnavailable);
        })
            .WithName("reindexBook").WithSummary("Rebuilds the search index of a book.")
            .Produces<BookDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        books.MapGet("/{id:guid}/file", async (Guid id, MerlAInDbContext db, IBookFileStore files, CancellationToken ct) =>
        {
            if (!await db.Books.AnyAsync(b => b.Id == id, ct))
            {
                return Results.NotFound();
            }

            var cached = await CachedFileAsync(id, files, ct);
            return cached is null
                ? Results.Problem("Le stockage des livres est indisponible.", statusCode: StatusCodes.Status503ServiceUnavailable)
                : Results.File(cached, "application/pdf", enableRangeProcessing: true);
        })
            .WithName("getBookFile").WithSummary("Downloads the original PDF; range requests are supported.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                operation.Responses ??= [];
                foreach (var (status, description) in new[] { ("200", "The PDF file."), ("206", "The requested byte range.") })
                {
                    operation.Responses[status] = new OpenApiResponse
                    {
                        Description = description,
                        Content = new Dictionary<string, OpenApiMediaType>
                        {
                            ["application/pdf"] = new() { Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" } },
                        },
                    };
                }

                return Task.CompletedTask;
            });
    }

    private static async Task<IResult> UploadAsync(
        HttpContext http,
        MerlAInDbContext db,
        IBookFileStore files,
        IBookImportQueue queue,
        IOptions<ImportOptions> options,
        TimeProvider clock,
        ILoggerFactory loggers,
        CancellationToken ct)
    {
        var maxBytes = options.Value.MaxFileMegabytes * 1024L * 1024L;
        var tooBig = Results.Problem($"Fichier trop volumineux (maximum {options.Value.MaxFileMegabytes} Mo).", statusCode: StatusCodes.Status413PayloadTooLarge);
        if (http.Request.ContentLength > maxBytes + 1024 * 1024)
        {
            return tooBig;
        }

        if (!http.Request.HasFormContentType)
        {
            return Results.Problem("Envoyez le PDF en multipart/form-data.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        {
            limit.MaxRequestBodySize = maxBytes + 1024 * 1024;
        }

        IFormCollection form;
        try
        {
            form = await http.Request.ReadFormAsync(new FormOptions { MultipartBodyLengthLimit = maxBytes + 1024 * 1024 }, ct);
        }
        catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
        {
            return tooBig;
        }

        var file = form.Files.GetFile("file");
        if (file is null || file.Length == 0)
        {
            return Results.Problem("Aucun fichier reçu.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (file.Length > maxBytes)
        {
            return tooBig;
        }

        var path = Path.Combine(Path.GetTempPath(), $"merlain-upload-{Guid.NewGuid():N}.pdf");
        try
        {
            string sha;
            await using (var target = File.Create(path))
            {
                await file.CopyToAsync(target, ct);
                target.Position = 0;
                sha = Convert.ToHexString(await SHA256.HashDataAsync(target, ct));
            }

            if (await db.Books.FirstOrDefaultAsync(b => b.Sha256 == sha, ct) is { } existing)
            {
                return Duplicate(existing);
            }

            PdfInfo info;
            try
            {
                info = PdfFiles.Inspect(path);
            }
            catch (PdfRejectedException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
            }

            var name = Path.GetFileName(file.FileName);
            var book = new Book
            {
                Id = Guid.NewGuid(),
                Sha256 = sha,
                FileName = name,
                Title = info.Title ?? Path.GetFileNameWithoutExtension(name),
                Language = LanguageGuess.From(info.SampleText),
                SizeBytes = file.Length,
                PageCount = info.PageCount,
                Status = BookStatus.Queued,
                ForceOcr = bool.TryParse(form["forceOcr"], out var force) && force,
                CreatedAt = clock.GetUtcNow().UtcDateTime,
            };
            book.LeaseExpiresAt = book.CreatedAt.AddSeconds(options.Value.RequeueAfterSeconds);

            try
            {
                await files.SaveAsync(BookImporter.FileKey(book.Id), path, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                loggers.CreateLogger(nameof(BookEndpoints)).LogError(ex, "Object storage rejected the upload.");
                return Results.Problem("Le stockage des livres est indisponible ; réessayez.", statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            db.Books.Add(book);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                var other = await db.Books.FirstOrDefaultAsync(b => b.Sha256 == sha, ct);
                if (other is null)
                {
                    throw;
                }

                return Duplicate(other);
            }

            await HandOverAsync(queue, book.Id);
            return Results.Created($"/api/v1/books/{book.Id}", BookDto.From(book));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// The book is saved: it is handed over even when the client has left. A failed hand-over is not an error for
    /// the request, because the sweeper hands the book over again once its grace period is over.
    /// </summary>
    private static ValueTask<bool> HandOverAsync(IBookImportQueue queue, Guid bookId) => queue.TryEnqueueAsync(bookId, CancellationToken.None);

    private static IResult Duplicate(Book existing) => Results.Problem(
        $"Ce fichier a déjà été importé : « {existing.Title} ».",
        statusCode: StatusCodes.Status409Conflict,
        extensions: new Dictionary<string, object?> { ["bookId"] = existing.Id });

    private static async Task<string?> CachedFileAsync(Guid id, IBookFileStore files, CancellationToken ct)
    {
        var directory = Path.Combine(Path.GetTempPath(), "merlain-cache");
        Directory.CreateDirectory(directory);
        var cached = Path.Combine(directory, $"{id}.pdf");
        if (File.Exists(cached))
        {
            return cached;
        }

        var partial = $"{cached}.{Guid.NewGuid():N}.part";
        try
        {
            await files.DownloadAsync(BookImporter.FileKey(id), partial, ct);
            File.Move(partial, cached, overwrite: true);
            return cached;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
        finally
        {
            File.Delete(partial);
        }
    }
}
