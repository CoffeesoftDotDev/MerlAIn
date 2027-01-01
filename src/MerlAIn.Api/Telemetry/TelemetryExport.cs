using MerlAIn.Api.Agent;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace MerlAIn.Api.Telemetry;

/// <summary>The process a <see cref="TelemetryExport"/> reports for: it decides which services are exported.</summary>
internal enum TelemetryHost
{
    /// <summary>The HTTP API, with its agent and its search calls.</summary>
    Api,

    /// <summary>The import worker.</summary>
    ImportWorker,

    /// <summary>The search service (<c>--search-service</c>): the search engine behind its HTTP routes.</summary>
    SearchService,
}

/// <summary>
/// Exports the telemetry of every logical service over OTLP, each under its own resource. A provider has a
/// single resource, so each service gets its own tracer provider (and meter provider when it measures);
/// this is how the backend lists them separately although they run in one process. Their traces still
/// connect, because the spans share the trace id of the request. The exporter settings come from the
/// standard <c>OTEL_EXPORTER_OTLP_*</c> configuration keys. The worker exports one service, whose instance id
/// carries <c>Import:WorkerInstance</c> so that its replicas are told apart. The search service exports one too,
/// <see cref="TelemetryServices.ApiSearch"/>, with the request spans of its routes and its calls to the engine.
/// </summary>
internal sealed class TelemetryExport(IConfiguration configuration, TelemetryHost host = TelemetryHost.Api) : IHostedService
{
    private sealed record Component(string Service, Action<TracerProviderBuilder>? Tracing = null, bool Metrics = false);

    private static readonly int FlushTimeoutMilliseconds = (int)TimeSpan.FromSeconds(5).TotalMilliseconds;

    private static readonly Component[] ApiComponents =
    [
        new(TelemetryServices.Api, tracing => tracing.AddAspNetCoreInstrumentation()),
        // Provider exception messages never leave the process; see AgentTelemetryProcessor.
        new(TelemetryServices.AgentChat, tracing => tracing.AddProcessor(new AgentTelemetryProcessor()), Metrics: true),
        new(TelemetryServices.ApiSearch),
    ];

    // While the search port is in-process, the importer's indexing calls show in the worker's resource, not in a
    // search service of its own, which would be a second instance of the API's. With the Dapr transport they are
    // the search service's (it owns the resource), and the source listed here then has no spans.
    private static readonly Component[] ImportWorkerComponents =
    [
        new(TelemetryServices.ImportWorker, tracing => tracing.AddSource(TelemetryServices.ApiSearch)),
    ];

    // The request spans of the routes (their parent is the trace context the sidecars forward) and the engine calls.
    private static readonly Component[] SearchServiceComponents =
    [
        new(TelemetryServices.ApiSearch, tracing => tracing.AddAspNetCoreInstrumentation()),
    ];

    private readonly object _stopping = new();
    private readonly List<TracerProvider> _tracers = [];
    private readonly List<MeterProvider> _meters = [];

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var instance = host == TelemetryHost.ImportWorker ? configuration["Import:WorkerInstance"] : null;
        var components = host switch
        {
            TelemetryHost.ImportWorker => ImportWorkerComponents,
            TelemetryHost.SearchService => SearchServiceComponents,
            _ => ApiComponents,
        };
        foreach (var (service, tracing, metrics) in components)
        {
            var tracer = Sdk.CreateTracerProviderBuilder()
                .ConfigureServices(services => services.AddSingleton(configuration))
                .ConfigureResource(resource => resource.AddMerlAInService(service, instance))
                .AddSource(service);
            tracing?.Invoke(tracer);
            _tracers.Add(tracer.AddOtlpExporter().Build());

            if (metrics)
            {
                _meters.Add(Sdk.CreateMeterProviderBuilder()
                    .ConfigureServices(services => services.AddSingleton(configuration))
                    .ConfigureResource(resource => resource.AddMerlAInService(service, instance))
                    .AddMeter(service)
                    .AddOtlpExporter()
                    .Build());
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Sends what is still buffered, within a short delay, before the process ends. The host may call this more
    /// than once, at the same time (the entry point's <c>RunAsync</c> stops it too, which shows in
    /// <c>WebApplicationFactory</c> tests): the calls wait for one another and only the first has anything to stop,
    /// because the SDK providers are not safe to dispose from two threads.
    /// </summary>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_stopping)
        {
            foreach (var tracer in _tracers)
            {
                tracer.ForceFlush(FlushTimeoutMilliseconds);
                tracer.Dispose();
            }

            foreach (var meter in _meters)
            {
                meter.ForceFlush(FlushTimeoutMilliseconds);
                meter.Dispose();
            }

            _tracers.Clear();
            _meters.Clear();
        }

        return Task.CompletedTask;
    }
}
