using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Search;

/// <summary>The part a process plays in searching.</summary>
public enum SearchRole
{
    /// <summary>A process that searches or indexes: the API, the import worker and the commands.</summary>
    Client,

    /// <summary>The search service: it is the engine, and only the engine.</summary>
    Service,
}

/// <summary>Registers what a process gets for the search port, according to its role and to <c>Search__Transport</c>.</summary>
public static partial class SearchRegistration
{
    // A Dapr app id ends up in the path of the invocation: keep it to what one URL segment can carry.
    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex AppIdPattern();

    /// <summary>
    /// <list type="bullet">
    /// <item><description><c>Client</c> with <c>InProcess</c>: the Meilisearch client, <see cref="MeilisearchSectionSearch"/> and its spans.</description></item>
    /// <item><description><c>Client</c> with <c>Dapr</c>: <see cref="DaprSectionSearch"/> over the sidecar of the process; no engine client, no spans of its own.</description></item>
    /// <item><description><c>Service</c> with <c>InProcess</c>: the same as a client with <c>InProcess</c>.</description></item>
    /// <item><description><c>Service</c> with <c>Dapr</c>: refused, the service is the engine and would call itself.</description></item>
    /// </list>
    /// </summary>
    public static IServiceCollection AddSectionSearch(this IServiceCollection services, IConfiguration configuration, SearchRole role)
    {
        services.AddOptions<SearchOptions>()
            .Bind(configuration.GetSection("Search"))
            .Validate(o => o.QueryTimeoutSeconds > 0, "Search__QueryTimeoutSeconds must be positive.")
            .Validate(o => o.IndexTimeoutSeconds > 0, "Search__IndexTimeoutSeconds must be positive.")
            .Validate(o => AppIdPattern().IsMatch(o.ServiceAppId), "Search__ServiceAppId must be made of letters, digits and hyphens.")
            .ValidateOnStart();

        var transport = configuration.GetValue<SearchTransportKind>("Search:Transport");
        if (role == SearchRole.Service && transport == SearchTransportKind.Dapr)
        {
            throw new InvalidOperationException(
                "The search service is the engine and would call itself: set Search__Transport=InProcess for it.");
        }

        if (transport == SearchTransportKind.Dapr)
        {
            // The sidecar address is always read from the settings. AddBookImport binds the same options with its own
            // validator; the two coexist.
            services.AddOptions<DaprOptions>()
                .Bind(configuration.GetSection("Dapr"))
                .Validate(
                    o => Uri.TryCreate(o.HttpEndpoint, UriKind.Absolute, out var endpoint) && endpoint.Scheme is "http" or "https",
                    "Dapr__HttpEndpoint must be an http(s) address such as http://localhost:3500.")
                .ValidateOnStart();
            services.AddHttpClient(DaprSectionSearch.HttpClientName, (provider, client) =>
            {
                client.BaseAddress = new Uri(provider.GetRequiredService<IOptions<DaprOptions>>().Value.HttpEndpoint.TrimEnd('/') + "/");
                // Each call carries its own budget (Search__QueryTimeoutSeconds, Search__IndexTimeoutSeconds).
                client.Timeout = Timeout.InfiniteTimeSpan;
            });
            services.AddSingleton<ISectionSearch, DaprSectionSearch>();
            return services;
        }

        services.AddHttpClient(MeilisearchSectionSearch.HttpClientName, (provider, client) =>
        {
            var search = provider.GetRequiredService<IOptions<SearchOptions>>().Value;
            client.BaseAddress = new Uri(search.Url.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(30);
            if (!string.IsNullOrEmpty(search.ApiKey))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", search.ApiKey);
            }
        });
        services.AddSingleton<MeilisearchSectionSearch>();
        services.AddSingleton<ISectionSearch>(provider => new TracedSectionSearch(provider.GetRequiredService<MeilisearchSectionSearch>()));
        return services;
    }
}
