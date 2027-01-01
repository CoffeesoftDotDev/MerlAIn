namespace MerlAIn.Api.Search;

/// <summary>
/// Starts the process as the search service: it serves the search port over HTTP to the processes that call it
/// through Dapr service invocation, and nothing else (ADR 0011). Like the import worker, this is a role of the
/// process, not a capability, so it adds no operation to the public API (ADR 0005). It never migrates the database,
/// never maps an API route, never serves the web client and never imports: it only needs the search engine.
/// </summary>
public static class SearchServiceCommand
{
    /// <summary>The argument that selects the role.</summary>
    public const string Name = "--search-service";

    /// <summary>
    /// Maps the service's routes behind an exception handler. The import worker's command has no handler, because its
    /// only route cannot fail; an engine call can.
    /// </summary>
    public static void Map(WebApplication app)
    {
        app.UseExceptionHandler();
        app.MapSearchService();
    }

    /// <summary>Maps the service's routes, then serves them until the process is told to stop.</summary>
    public static async Task<int> RunAsync(WebApplication app)
    {
        Map(app);
        await app.RunAsync();
        return 0;
    }
}
