using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Search;

/// <summary>
/// The search port over Dapr service invocation (ADR 0011). Every call goes to the sidecar of this process, which
/// forwards it to the sidecar of the search service, which calls the service's routes
/// (<see cref="SearchServiceContract"/>). The callers do not change: a failure is a
/// <see cref="SearchUnavailableException"/> that carries the French message the in-process engine would have given.
/// The trace context of the caller is forwarded, so that the request spans of the service continue its trace; the
/// calls are not wrapped in spans of their own, because the search service owns the
/// <c>MerlAIn.Api.Search</c> resource. The client uses no Dapr SDK: service invocation is one HTTP call.
/// </summary>
public sealed class DaprSectionSearch(
    IHttpClientFactory clients,
    IOptions<SearchOptions> options,
    ILogger<DaprSectionSearch> logger) : ISectionSearch
{
    /// <summary>Name of the HTTP client whose base address is the sidecar of this process.</summary>
    public const string HttpClientName = "dapr-search";

    private const string Unreachable = "La recherche ne répond pas.";
    private const string TooSlow = "La recherche ne répond pas à temps.";
    private const string Unreadable = "La recherche a renvoyé une réponse illisible.";

    // Dapr's own code for "the sidecar could not reach the service": the same outage as a refused connection.
    private const string DirectInvocationFailed = "ERR_DIRECT_INVOKE";

    private TimeSpan QueryBudget => TimeSpan.FromSeconds(options.Value.QueryTimeoutSeconds);

    private TimeSpan IndexBudget => TimeSpan.FromSeconds(options.Value.IndexTimeoutSeconds);

    public Task IndexAsync(IReadOnlyList<SearchSection> sections, CancellationToken ct = default) =>
        InvokeAsync(
            "index sections", HttpMethod.Post, SearchServiceContract.SectionsPath,
            new SearchSectionsRequest(sections), IndexBudget, Done, ct);

    public Task ReplaceBookAsync(Guid bookId, IReadOnlyList<SearchSection> sections, CancellationToken ct = default) =>
        InvokeAsync(
            "replace book sections", HttpMethod.Put, SearchServiceContract.BookSectionsPath(bookId),
            new SearchSectionsRequest(sections), IndexBudget, Done, ct);

    public Task<SearchResults> SearchAsync(string query, SearchMode mode, int limit, double? semanticRatio = null, CancellationToken ct = default) =>
        InvokeAsync(
            "search sections", HttpMethod.Post, SearchServiceContract.QueriesPath,
            new SearchQueryRequest(query, mode, limit, semanticRatio), QueryBudget,
            async (response, token) =>
                await response.Content.ReadFromJsonAsync<SearchResults>(SearchServiceContract.Json, token)
                ?? throw new SearchUnavailableException(Unreadable),
            ct);

    private static Task<bool> Done(HttpResponseMessage response, CancellationToken ct) => Task.FromResult(true);

    /// <summary>
    /// Sends one call through the sidecar and reads its answer, all within <paramref name="budget"/>. The HTTP client
    /// never times out by itself: a write lasts as long as the engine's own waits, so each call carries its own budget.
    /// </summary>
    private async Task<T> InvokeAsync<T>(
        string operation,
        HttpMethod method,
        string path,
        object body,
        TimeSpan budget,
        Func<HttpResponseMessage, CancellationToken, Task<T>> read,
        CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(budget);
        try
        {
            using var request = new HttpRequestMessage(method, $"v1.0/invoke/{options.Value.ServiceAppId}/method{path}")
            {
                Content = JsonContent.Create(body, body.GetType(), options: SearchServiceContract.Json),
            };
            InjectTraceContext(request);
            using var response = await clients.CreateClient(HttpClientName).SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw await FailureAsync(operation, response, timeout.Token);
            }

            return await read(response, timeout.Token);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning("Search service call {Operation} could not reach the sidecar ({ErrorType}).", operation, ex.GetType().Name);
            throw new SearchUnavailableException(Unreachable, ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Search service call {Operation} did not answer within {Seconds} seconds.", operation, budget.TotalSeconds);
            throw new SearchUnavailableException(TooSlow, ex);
        }
        catch (JsonException ex)
        {
            logger.LogWarning("Search service call {Operation} returned a body that cannot be read.", operation);
            throw new SearchUnavailableException(Unreadable, ex);
        }
    }

    /// <summary>
    /// Turns an unsuccessful answer into the exception the in-process port would have thrown: the service's own 503
    /// (its problem detail), Dapr's failure to reach the service, or a refusal.
    /// </summary>
    private async Task<SearchUnavailableException> FailureAsync(string operation, HttpResponseMessage response, CancellationToken ct)
    {
        var (detail, errorCode, message) = ReadProblem(await response.Content.ReadAsStringAsync(ct));
        var status = (int)response.StatusCode;
        if (response.StatusCode == HttpStatusCode.ServiceUnavailable && !string.IsNullOrWhiteSpace(detail))
        {
            return new SearchUnavailableException(detail);
        }

        // Only Dapr's own error is quoted: the body of an application error could hold anything.
        if (errorCode is null)
        {
            logger.LogWarning("Search service call {Operation} failed with HTTP {Status}.", operation, status);
        }
        else
        {
            logger.LogWarning("Search service call {Operation} failed with HTTP {Status} ({ErrorCode}): {DaprMessage}", operation, status, errorCode, message);
        }

        return response.StatusCode == HttpStatusCode.InternalServerError && errorCode == DirectInvocationFailed
            ? new SearchUnavailableException(Unreachable)
            : new SearchUnavailableException($"La recherche a refusé la requête ({status}).");
    }

    private static (string? Detail, string? ErrorCode, string? Message) ReadProblem(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object
                ? (StringOf(root, "detail"), StringOf(root, "errorCode"), StringOf(root, "message"))
                : default;
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static string? StringOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>
    /// Puts the W3C trace context of the caller on the request, replacing a header that is already there. It does not
    /// depend on the handler chain of the HTTP client, so that a test can assert it.
    /// </summary>
    private static void InjectTraceContext(HttpRequestMessage request)
    {
        if (Activity.Current is not { } activity)
        {
            return;
        }

        DistributedContextPropagator.Current.Inject(activity, request, static (carrier, name, value) =>
        {
            var headers = ((HttpRequestMessage)carrier!).Headers;
            headers.Remove(name);
            headers.TryAddWithoutValidation(name, value);
        });
    }
}
