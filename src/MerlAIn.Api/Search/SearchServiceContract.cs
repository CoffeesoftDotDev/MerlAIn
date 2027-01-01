using System.Text.Json;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MerlAIn.Api.Search;

/// <summary>Body of <c>POST /queries</c>: the arguments of <see cref="ISectionSearch.SearchAsync"/>.</summary>
public sealed record SearchQueryRequest(string Query, SearchMode Mode, int Limit, double? SemanticRatio = null);

/// <summary>Body of <c>POST /sections</c> and of <c>PUT /books/{bookId}/sections</c>: the passages to write.</summary>
public sealed record SearchSectionsRequest(IReadOnlyList<SearchSection> Sections);

/// <summary>
/// The internal contract of the search service, version 1 (ADR 0011): its routes, its messages and its JSON settings,
/// shared by the service and by the client that calls it through Dapr service invocation, so that the two cannot
/// drift. The messages are the types of the search port itself (<see cref="SearchSection"/>, <see cref="SearchResults"/>…).
/// It is not part of the public API (ADR 0005): it is published in <c>contracts/internal/</c> and a snapshot test
/// guards it.
/// </summary>
public static class SearchServiceContract
{
    /// <summary>The base path of every operation; the version is part of it.</summary>
    public const string BasePath = "/internal/search/v1";

    /// <summary>Relative to <see cref="BasePath"/>: <c>POST</c>, searches.</summary>
    public const string QueriesRoute = "/queries";

    /// <summary>Relative to <see cref="BasePath"/>: <c>POST</c>, writes passages (upsert by id).</summary>
    public const string SectionsRoute = "/sections";

    /// <summary>Relative to <see cref="BasePath"/>: <c>PUT</c>, makes the given passages the only ones of the book.</summary>
    public const string BookSectionsRoute = "/books/{bookId:guid}/sections";

    /// <summary>At the root of the service, not under <see cref="BasePath"/>: <c>GET</c>, liveness.</summary>
    public const string HealthRoute = "/health";

    /// <summary>The full path of <see cref="QueriesRoute"/>, as a client sends it.</summary>
    public const string QueriesPath = BasePath + QueriesRoute;

    /// <summary>The full path of <see cref="SectionsRoute"/>, as a client sends it.</summary>
    public const string SectionsPath = BasePath + SectionsRoute;

    /// <summary>Tag of the operations in the generated document.</summary>
    public const string Tag = "Search service";

    /// <summary>The settings both sides serialize with: the defaults of the host's own JSON settings and <see cref="ApiJson.Configure"/>.</summary>
    public static JsonSerializerOptions Json { get; } = CreateJson();

    /// <summary>The path of <see cref="BookSectionsRoute"/> for one book.</summary>
    public static string BookSectionsPath(Guid bookId) => $"{BasePath}/books/{bookId:D}/sections";

    /// <summary>Describes the generated document; the committed one is <c>contracts/internal/merlain-search-v1.json</c>.</summary>
    public static Task DescribeDocumentAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Title = "MerlAIn search service (internal)";
        document.Info.Description = """
            Internal contract of the MerlAIn search service (ADR 0011), started with `--search-service`. The API and
            the import worker call it through Dapr service invocation (app id `merlain-search`); it is never published
            and has no authentication. Every operation is idempotent, because Dapr retries transport failures.
            An engine that cannot serve a request answers 503 `application/problem+json`, whose `detail` is the message.
            """.ReplaceLineEndings("\n");
        // The server URL depends on the request; without it the committed contract stays stable.
        document.Servers?.Clear();
        document.Tags = new HashSet<OpenApiTag>
        {
            new() { Name = Tag, Description = "The search port (ISectionSearch) over HTTP, and a liveness probe." },
        };
        return Task.CompletedTask;
    }

    private static JsonSerializerOptions CreateJson()
    {
        // The host's defaults are the web defaults with relaxed escaping: taking them as they are makes the client write
        // the same bytes as the host, and keeps accented text at two bytes a letter instead of six.
        var options = new JsonOptions().SerializerOptions;
        ApiJson.Configure(options);
        return options;
    }
}
