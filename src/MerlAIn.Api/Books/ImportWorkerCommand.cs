namespace MerlAIn.Api.Books;

/// <summary>
/// Starts the process as the import worker: it imports the books that reach it through the broker and serves
/// nothing but its health. This is a role of the process, not a capability, so it adds no operation outside the
/// API (ADR 0005). The worker never migrates the database (the API owns the schema), never maps API routes and
/// never serves the web client.
/// </summary>
public static class ImportWorkerCommand
{
    public const string Name = "--import-worker";

    /// <summary>
    /// Maps the worker's only route: <c>/health</c> answers 200 while the worker is subscribed to the import
    /// requests and 503 otherwise.
    /// </summary>
    public static void MapHealth(IEndpointRouteBuilder endpoints)
    {
        var subscription = endpoints.ServiceProvider.GetRequiredService<ImportSubscriptionState>();

        // Anonymous: the container's health check has no session, and the fallback authorization policy registered
        // with the rest of the application would reject it.
        endpoints.MapGet("/health", () => subscription.Subscribed
                ? Results.Json(new HealthResponse("ok"))
                : Results.Json(new HealthResponse("not subscribed"), statusCode: StatusCodes.Status503ServiceUnavailable))
            .AllowAnonymous();
    }

    /// <summary>Serves the health, then lets the hosted services (subscriber, sweeper, telemetry) work until the process is told to stop.</summary>
    public static async Task<int> RunAsync(WebApplication app)
    {
        MapHealth(app);
        await app.RunAsync();
        return 0;
    }
}
