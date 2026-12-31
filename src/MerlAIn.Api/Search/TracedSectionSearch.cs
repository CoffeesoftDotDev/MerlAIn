using System.Diagnostics;
using MerlAIn.Api.Telemetry;

namespace MerlAIn.Api.Search;

/// <summary>
/// Traces every call to the search engine as a span of the <see cref="TelemetryServices.ApiSearch"/> service.
/// Spans carry counts and the search mode, never the query, which derives from the conversations.
/// </summary>
public sealed class TracedSectionSearch(ISectionSearch inner) : ISectionSearch
{
    private static readonly ActivitySource Source = new(TelemetryServices.ApiSearch);

    public Task IndexAsync(IReadOnlyList<SearchSection> sections, CancellationToken ct = default) =>
        TraceAsync("index sections", activity =>
        {
            activity?.SetTag("merlain.search.sections", sections.Count);
            return inner.IndexAsync(sections, ct);
        });

    public Task ReplaceBookAsync(Guid bookId, IReadOnlyList<SearchSection> sections, CancellationToken ct = default) =>
        TraceAsync("replace book sections", activity =>
        {
            activity?.SetTag("merlain.search.sections", sections.Count);
            return inner.ReplaceBookAsync(bookId, sections, ct);
        });

    public Task<SearchResults> SearchAsync(string query, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default) =>
        TraceAsync("search sections", async activity =>
        {
            activity?.SetTag("merlain.search.limit", limit);
            var results = await inner.SearchAsync(query, mode, limit, semanticRatio, ct);
            activity?.SetTag("merlain.search.mode", results.Mode.ToString());
            activity?.SetTag("merlain.search.hits", results.Hits.Count);
            return results;
        });

    private static async Task TraceAsync(string operation, Func<Activity?, Task> call) =>
        await TraceAsync<object?>(operation, async activity =>
        {
            await call(activity);
            return null;
        });

    /// <summary>Runs the call inside a span; a failure marks it without recording the exception message.</summary>
    private static async Task<T> TraceAsync<T>(string operation, Func<Activity?, Task<T>> call)
    {
        using var activity = Source.StartActivity(operation);
        try
        {
            return await call(activity);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            activity?.SetTag("error.type", ex.GetType().FullName);
            throw;
        }
    }
}
