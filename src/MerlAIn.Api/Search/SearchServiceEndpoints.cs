using Microsoft.AspNetCore.Mvc;

namespace MerlAIn.Api.Search;

/// <summary>
/// The search port over HTTP, for the search service (ADR 0011). These routes are the internal contract
/// (<see cref="SearchServiceContract"/>), not the public API (ADR 0005). They answer without a session: the service has
/// no authentication and no published port, only the sidecars of the processes that call it reach it.
/// </summary>
public static class SearchServiceEndpoints
{
    /// <summary>
    /// A replace carries the passages of a whole book. The sidecars let 64 MiB through (<c>--max-body-size</c>), so the
    /// service must too: Kestrel's own limit, about 30 MB, would refuse a large book that reached it.
    /// </summary>
    public const long MaxBodyBytes = 64L * 1024 * 1024;

    /// <summary>Maps the three operations of the search port and the liveness probe.</summary>
    public static void MapSearchService(this IEndpointRouteBuilder app)
    {
        // Anonymous: the fallback authorization policy registered with the rest of the application would reject a
        // call without a session. The body limit is endpoint metadata because the body is bound before any filter runs.
        var search = app.MapGroup(SearchServiceContract.BasePath)
            .AllowAnonymous()
            .WithTags(SearchServiceContract.Tag)
            .WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes))
            .AddEndpointFilter(MapUnavailableAsync)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        search.MapPost(
                SearchServiceContract.QueriesRoute,
                (SearchQueryRequest request, ISectionSearch sections, CancellationToken ct) =>
                    sections.SearchAsync(request.Query, request.Mode, request.Limit, request.SemanticRatio, ct))
            .WithName("searchQuery").WithSummary("Searches the passages and returns the best hits.")
            .Produces<SearchResults>();

        search.MapPost(
                SearchServiceContract.SectionsRoute,
                async (SearchSectionsRequest request, ISectionSearch sections, CancellationToken ct) =>
                {
                    await sections.IndexAsync(request.Sections, ct);
                    return TypedResults.NoContent();
                })
            .WithName("indexSections").WithSummary("Writes passages, replacing those that have the same id.")
            .Produces(StatusCodes.Status204NoContent);

        search.MapPut(
                SearchServiceContract.BookSectionsRoute,
                async (Guid bookId, SearchSectionsRequest request, ISectionSearch sections, CancellationToken ct) =>
                {
                    await sections.ReplaceBookAsync(bookId, request.Sections, ct);
                    return TypedResults.NoContent();
                })
            .WithName("replaceBookSections")
            .WithSummary("Makes the given passages the only ones of the book; an empty list removes the book.")
            .Produces(StatusCodes.Status204NoContent);

        // Liveness only: an engine that is down is reported by the calls, not by the probe, so that the service
        // stays reachable to say so.
        app.MapGet(SearchServiceContract.HealthRoute, () => new HealthResponse("ok"))
            .AllowAnonymous()
            .WithName("getSearchServiceHealth").WithSummary("Liveness probe.").WithTags(SearchServiceContract.Tag);
    }

    /// <summary>Answers an engine that cannot serve the call as a 503 problem whose detail is the message, as the public API does.</summary>
    private static async ValueTask<object?> MapUnavailableAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            return await next(context);
        }
        catch (SearchUnavailableException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
