using OpenTelemetry.Resources;

namespace MerlAIn.Api.Telemetry;

/// <summary>
/// The logical services of MerlAIn, as an observability backend lists them. Each one is exported as its
/// own OpenTelemetry resource. The agent, search and worker services also own an
/// <see cref="System.Diagnostics.ActivitySource"/> named after them (and the agent a meter); the spans of
/// <see cref="Api"/> come from the ASP.NET Core instrumentation, and the application logs, written by the
/// host's loggers, share its resource. The names follow
/// <c>MerlAIn.Api.&lt;Capability&gt;</c> for what the HTTP API does,
/// <c>MerlAIn.Agent.&lt;Capability&gt;</c> for what an agent does and
/// <c>MerlAIn.Worker.&lt;Capability&gt;</c> for what a background worker does. They are read by dashboards and
/// alerts: never rename one casually. The tree is described in ADR 0009.
/// </summary>
/// <remarks>
/// To add a service, declare its name here, create its source or meter with that name, then list it in
/// <c>TelemetryExport</c>.
/// </remarks>
public static class TelemetryServices
{
    /// <summary>The HTTP surface: requests received by the API.</summary>
    public const string Api = "MerlAIn.Api";

    /// <summary>The Grimoire agent that answers conversations: runs, model calls and tool calls.</summary>
    public const string AgentChat = "MerlAIn.Agent.Chat";

    /// <summary>
    /// The search: the request spans of the search service and its calls to the engine. In-process, the process that
    /// searches exports the calls itself; with the Dapr transport, only the search service does (ADR 0011).
    /// </summary>
    public const string ApiSearch = "MerlAIn.Api.Search";

    /// <summary>The import worker: the book imports it receives from the broker.</summary>
    public const string ImportWorker = "MerlAIn.Worker.Import";

    /// <summary>
    /// Names the resource of a service. Its instance id is its name: left alone, the SDK generates a random id at
    /// each start, and the dashboard then lists every restart as another resource (<c>MerlAIn.Api-1a2b3c4d</c>).
    /// The replicas of one service tell themselves apart with <paramref name="instance"/>, which is appended
    /// (<c>MerlAIn.Worker.Import-2</c>) and must stay the same each time the same replica starts.
    /// </summary>
    public static ResourceBuilder AddMerlAInService(this ResourceBuilder resource, string service, string? instance = null) =>
        resource.AddService(service, serviceInstanceId: string.IsNullOrWhiteSpace(instance) ? service : $"{service}-{instance.Trim()}");
}
