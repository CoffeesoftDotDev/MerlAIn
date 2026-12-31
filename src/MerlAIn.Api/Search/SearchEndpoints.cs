using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MerlAIn.Api.Search;

public sealed record SearchRequest(
    [property: MaxLength(SearchEndpoints.MaxQueryLength)] string? Q,
    [property: Description("Hybrid when absent.")] string? Mode,
    [property: Range(1, SearchEndpoints.MaxLimit), Description("6 when absent.")] int? Limit,
    [property: Range(0.0, 1.0), Description("Hybrid mode only.")] double? SemanticRatio);

public sealed record SearchResponse(SearchMode Mode, string? Notice, IReadOnlyList<Citation> Hits);

/// <summary>Cited search over the imported books (ADR 0005).</summary>
public static class SearchEndpoints
{
    internal const int MaxQueryLength = 2000;
    internal const int MaxLimit = 20;
    private const int DefaultLimit = 6;

    public static void MapSearchEndpoints(this IEndpointRouteBuilder app) =>
        app.MapPost("/search", async (SearchRequest request, BookSearch search, CancellationToken ct) =>
        {
            var query = request.Q?.Trim();
            if (string.IsNullOrEmpty(query) || query.Length > MaxQueryLength)
            {
                return Invalid($"La recherche doit contenir entre 1 et {MaxQueryLength} caractères.");
            }

            var mode = SearchMode.Hybrid;
            if (request.Mode is not null)
            {
                // Names only: Enum.TryParse would also accept numbers such as "7".
                var name = Enum.GetNames<SearchMode>()
                    .FirstOrDefault(n => n.Equals(request.Mode, StringComparison.OrdinalIgnoreCase));
                if (name is null)
                {
                    return Invalid($"Mode inconnu ; attendu : {string.Join(", ", Enum.GetNames<SearchMode>())}.");
                }

                mode = Enum.Parse<SearchMode>(name);
            }

            var limit = request.Limit ?? DefaultLimit;
            if (limit is < 1 or > MaxLimit)
            {
                return Invalid($"La limite doit être comprise entre 1 et {MaxLimit}.");
            }

            if (request.SemanticRatio is { } ratio && (mode != SearchMode.Hybrid || ratio is < 0 or > 1))
            {
                return Invalid("Le ratio sémantique va de 0 à 1 et ne s'applique qu'au mode hybride.");
            }

            try
            {
                var result = await search.SearchAsync(query, mode, limit, request.SemanticRatio, ct);
                return Results.Ok(new SearchResponse(result.Mode, result.Notice, result.Citations));
            }
            catch (SearchUnavailableException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        })
            .WithName("searchBooks").WithSummary("Searches the imported books and returns cited passages.")
            .WithTags(ApiTags.Search)
            .Produces<SearchResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    /// <summary>Documents what the handler enforces and the string-bound mode.</summary>
    public static Task DescribeRequestAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken ct)
    {
        if (context.JsonTypeInfo.Type == typeof(SearchRequest) && schema.Properties?["mode"] is OpenApiSchema mode
            && schema.Properties["q"] is OpenApiSchema q)
        {
            schema.Required = new HashSet<string> { "q" };
            q.Type = JsonSchemaType.String;
            mode.Type = JsonSchemaType.String;
            mode.Enum = [.. Enum.GetNames<SearchMode>().Select(n => (JsonNode)n)];
        }

        return Task.CompletedTask;
    }

    private static IResult Invalid(string detail) => Results.Problem(detail, statusCode: StatusCodes.Status400BadRequest);
}
