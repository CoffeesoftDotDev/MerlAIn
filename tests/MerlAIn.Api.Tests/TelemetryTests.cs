using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net.Http.Json;
using MerlAIn.Api.Search;
using MerlAIn.Api.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MerlAIn.Api.Tests;

/// <summary>Service names exported to the observability backend, and the spans of the search service.</summary>
public class TelemetryTests
{
    private static readonly string[] Services = [TelemetryServices.Api, TelemetryServices.AgentChat, TelemetryServices.ApiSearch];

    [Fact]
    public async Task Each_service_exports_under_its_own_name_and_the_same_instance_id_at_every_start()
    {
        await using var receiver = await OtlpReceiver.StartAsync();

        var first = await ExportAsync(receiver);
        var second = await ExportAsync(receiver);

        Assert.Equal(Services.Order(), first.Keys.Order());
        foreach (var service in Services)
        {
            Assert.Equal(service, first[service]);
            Assert.Equal(service, second[service]);
        }

        Assert.Contains(receiver.Bodies, b => b.Signal == "metrics" && b.Resource["service.name"] == TelemetryServices.AgentChat);
    }

    [Theory]
    [InlineData(null, "MerlAIn.Worker.Import")]
    [InlineData("2", "MerlAIn.Worker.Import-2")]
    public async Task The_import_worker_exports_under_its_own_name_with_an_instance_id_per_replica(string? replica, string instanceId)
    {
        await using var receiver = await OtlpReceiver.StartAsync();
        var first = receiver.Bodies.Count;
        var export = new TelemetryExport(Configure(receiver, replica), TelemetryHost.ImportWorker);

        await export.StartAsync(CancellationToken.None);
        using (var import = new ActivitySource(TelemetryServices.ImportWorker))
        using (var search = new ActivitySource(TelemetryServices.ApiSearch))
        {
            using var importSpan = import.StartActivity("import book");
            Assert.NotNull(importSpan);
            using var indexSpan = search.StartActivity("index sections");
            Assert.NotNull(indexSpan);
        }

        await export.StopAsync(CancellationToken.None);

        // Both the import spans and the search spans are listed under the worker's resource, and nothing under the
        // API's services.
        var exports = receiver.Bodies.Skip(first).Where(b => b.Signal == "traces").ToList();
        Assert.NotEmpty(exports);
        Assert.All(exports, export =>
        {
            Assert.Equal(TelemetryServices.ImportWorker, export.Resource["service.name"]);
            Assert.Equal(instanceId, export.Resource["service.instance.id"]);
        });
        var scopes = exports.SelectMany(b => b.Scopes).ToList();
        Assert.Contains(TelemetryServices.ImportWorker, scopes);
        Assert.Contains(TelemetryServices.ApiSearch, scopes);
    }

    [Fact]
    public async Task The_search_service_exports_its_requests_and_its_engine_calls_under_its_own_name_and_nothing_else()
    {
        await using var receiver = await OtlpReceiver.StartAsync();
        var first = receiver.Bodies.Count;
        // The instance setting belongs to the worker: the service has one instance, named after itself.
        var export = new TelemetryExport(Configure(receiver, "2"), TelemetryHost.SearchService);

        await export.StartAsync(CancellationToken.None);
        using (var search = new ActivitySource(TelemetryServices.ApiSearch))
        using (var agent = new ActivitySource(TelemetryServices.AgentChat))
        using (var api = new ActivitySource(TelemetryServices.Api))
        {
            using var searchSpan = search.StartActivity("search sections");
            Assert.NotNull(searchSpan);
            using var agentSpan = agent.StartActivity("agent run");
            using var apiSpan = api.StartActivity("export check");
        }

        await using (var service = await SearchServiceHost.StartAsync(new RecordingSearch()))
        {
            (await service.GetTestClient().PostAsJsonAsync(
                SearchServiceContract.QueriesPath, new SearchQueryRequest("combat", SearchMode.Keyword, 5), SearchServiceContract.Json))
                .EnsureSuccessStatusCode();
        }

        await export.StopAsync(CancellationToken.None);

        var exports = receiver.Bodies.Skip(first).Where(b => b.Signal == "traces").ToList();
        Assert.NotEmpty(exports);
        Assert.All(exports, export =>
        {
            Assert.Equal(TelemetryServices.ApiSearch, export.Resource["service.name"]);
            Assert.Equal(TelemetryServices.ApiSearch, export.Resource["service.instance.id"]);
        });
        var scopes = exports.SelectMany(b => b.Scopes).ToList();
        Assert.Contains(TelemetryServices.ApiSearch, scopes);
        Assert.Contains(scopes, scope => scope.Contains("AspNetCore", StringComparison.Ordinal));
        Assert.DoesNotContain(TelemetryServices.AgentChat, scopes);
        Assert.DoesNotContain(TelemetryServices.Api, scopes);
    }

    [Fact]
    public async Task The_application_exports_telemetry_when_an_otlp_endpoint_is_configured()
    {
        await using var receiver = await OtlpReceiver.StartAsync();
        using (var factory = new ApiFactory())
        {
            factory.Settings["OTEL_EXPORTER_OTLP_ENDPOINT"] = receiver.Endpoint;
            factory.Settings["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf";

            Assert.Contains(factory.Services.GetServices<IHostedService>(), service => service is TelemetryExport);
            factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("MerlAIn.Api.Tests").LogWarning("export check");
        }

        // Logs come from the host's loggers, which have a single resource: the API's.
        Assert.Contains(receiver.Bodies, body => body.Signal == "logs"
            && body.Resource["service.name"] == TelemetryServices.Api
            && body.Resource["service.instance.id"] == TelemetryServices.Api);
    }

    [Fact]
    public async Task Stopping_the_export_several_times_at_once_is_harmless()
    {
        await using var receiver = await OtlpReceiver.StartAsync();
        var export = new TelemetryExport(Configure(receiver));
        await export.StartAsync(CancellationToken.None);

        // The generic host can stop a service twice at the same time: WebApplicationFactory does, because the
        // entry point's RunAsync stops the host as well.
        using var go = new ManualResetEventSlim();
        var stops = Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() => { go.Wait(); return export.StopAsync(CancellationToken.None); }))
            .ToArray();
        go.Set();

        await Task.WhenAll(stops);
    }

    [Fact]
    public async Task A_search_span_carries_counts_and_the_mode_but_never_the_query()
    {
        var spans = ListenTo(TelemetryServices.ApiSearch);
        const string query = "sensitive unique query";
        var inner = new FakeSearch { Answer = _ => [new SearchHit(new SearchSection("P1", Guid.NewGuid(), 3, "Sneak", "text"), 0.9)] };

        await new TracedSectionSearch(inner).SearchAsync(query, SearchMode.Hybrid, 7);

        var span = Assert.Single(spans, s => s.DisplayName == "search sections");
        Assert.Equal(7, span.GetTagItem("merlain.search.limit"));
        Assert.Equal(1, span.GetTagItem("merlain.search.hits"));
        Assert.Equal("Hybrid", span.GetTagItem("merlain.search.mode"));
        Assert.DoesNotContain(query, Describe(span));
    }

    [Fact]
    public async Task A_failing_search_marks_its_span_without_recording_the_exception_message()
    {
        var spans = ListenTo(TelemetryServices.ApiSearch);
        const string secret = "sensitive engine message";
        var inner = new FakeSearch { Answer = _ => throw new InvalidOperationException(secret) };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new TracedSectionSearch(inner).SearchAsync("rule", SearchMode.Keyword, 3));

        var span = Assert.Single(spans, s => s.DisplayName == "search sections");
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Equal(typeof(InvalidOperationException).FullName, span.GetTagItem("error.type"));
        Assert.DoesNotContain(secret, Describe(span));
    }

    private static ConcurrentBag<Activity> ListenTo(string source)
    {
        var spans = new ConcurrentBag<Activity>();
        var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == source,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);
        return spans;
    }

    private static string Describe(Activity span) => string.Join(" ", new[] { span.DisplayName, span.StatusDescription }
        .Concat(span.TagObjects.Select(t => t.Value?.ToString()))
        .Concat(span.Events.SelectMany(e => e.Tags.Select(t => t.Value?.ToString()))));

    private static IConfiguration Configure(OtlpReceiver receiver, string? workerInstance = null) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["OTEL_EXPORTER_OTLP_ENDPOINT"] = receiver.Endpoint,
        ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf",
        ["Import:WorkerInstance"] = workerInstance,
    }).Build();

    /// <summary>Starts the export, emits one span per service and one metric, stops, and returns the instance id by service.</summary>
    private static async Task<Dictionary<string, string>> ExportAsync(OtlpReceiver receiver)
    {
        var first = receiver.Bodies.Count;
        var export = new TelemetryExport(Configure(receiver));

        await export.StartAsync(CancellationToken.None);
        foreach (var service in Services)
        {
            // MerlAIn.Api has no source of its own in production (ASP.NET Core spans); the test emits one to
            // make its resource export.
            using var source = new ActivitySource(service);
            using var span = source.StartActivity("export check");
            Assert.NotNull(span);
        }

        using var meter = new Meter(TelemetryServices.AgentChat);
        meter.CreateCounter<int>("export.check").Add(1);
        await export.StopAsync(CancellationToken.None);

        // The receiver is itself an ASP.NET Core server, so the Api service also exports spans about its requests.
        return receiver.Bodies.Skip(first)
            .Where(b => b.Signal == "traces")
            .GroupBy(b => b.Resource["service.name"])
            .ToDictionary(g => g.Key, g => g.Select(b => b.Resource["service.instance.id"]).Distinct().Single());
    }

    /// <summary>A minimal OTLP/HTTP endpoint that keeps the resource attributes of every request it receives.</summary>
    private sealed class OtlpReceiver : IAsyncDisposable
    {
        private readonly WebApplication _app;

        private OtlpReceiver(WebApplication app, string endpoint, ConcurrentQueue<(string Signal, Dictionary<string, string> Resource, List<string> Scopes)> bodies)
        {
            _app = app;
            Endpoint = endpoint;
            Bodies = bodies;
        }

        public string Endpoint { get; }

        public ConcurrentQueue<(string Signal, Dictionary<string, string> Resource, List<string> Scopes)> Bodies { get; }

        public static async Task<OtlpReceiver> StartAsync()
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            var app = builder.Build();
            var received = new ConcurrentQueue<(string Signal, Dictionary<string, string> Resource, List<string> Scopes)>();
            app.MapPost("/v1/{signal}", async (string signal, HttpRequest request) =>
            {
                using var body = new MemoryStream();
                await request.Body.CopyToAsync(body);
                var bytes = body.ToArray();
                received.Enqueue((signal, Resource(bytes), Scopes(bytes)));
                return Results.Ok();
            });
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new OtlpReceiver(app, address, received);
        }

        public ValueTask DisposeAsync() => _app.DisposeAsync();

        /// <summary>
        /// Reads the names of the instrumentation scopes of an export request, that is the sources or meters that
        /// produced its data (field path 1, 2, 1, 1 in the OTLP protobuf).
        /// </summary>
        private static List<string> Scopes(byte[] request) => Fields(request).Where(f => f.Number == 1)
            .SelectMany(resourceData => Fields(resourceData.Payload).Where(f => f.Number == 2))
            .Select(scopeData => Fields(scopeData.Payload).FirstOrDefault(f => f.Number == 1).Payload)
            .Select(scope => scope is null ? null : Fields(scope).FirstOrDefault(f => f.Number == 1).Payload)
            .Select(name => name is null ? "" : System.Text.Encoding.UTF8.GetString(name))
            .ToList();

        /// <summary>Reads the string attributes of the resource of an export request (field path 1, 1, 1 in the OTLP protobuf).</summary>
        private static Dictionary<string, string> Resource(byte[] request)
        {
            var resource = Fields(request).Where(f => f.Number == 1)
                .SelectMany(f => Fields(f.Payload)).First(f => f.Number == 1).Payload;
            return Fields(resource).Where(f => f.Number == 1).Select(attribute =>
            {
                var keyValue = Fields(attribute.Payload).ToList();
                var key = System.Text.Encoding.UTF8.GetString(keyValue.First(f => f.Number == 1).Payload);
                var value = Fields(keyValue.First(f => f.Number == 2).Payload).FirstOrDefault(f => f.Number == 1).Payload;
                return (key, value: value is null ? "" : System.Text.Encoding.UTF8.GetString(value));
            }).ToDictionary(p => p.key, p => p.value);
        }

        private static IEnumerable<(int Number, byte[] Payload)> Fields(byte[] message)
        {
            var position = 0;
            while (position < message.Length)
            {
                var tag = Varint(message, ref position);
                var number = (int)(tag >> 3);
                switch (tag & 7)
                {
                    case 0:
                        Varint(message, ref position);
                        yield return (number, []);
                        break;
                    case 1:
                        position += 8;
                        yield return (number, []);
                        break;
                    case 2:
                        var length = (int)Varint(message, ref position);
                        yield return (number, message[position..(position + length)]);
                        position += length;
                        break;
                    case 5:
                        position += 4;
                        yield return (number, []);
                        break;
                    default:
                        throw new InvalidDataException("Unsupported protobuf wire type.");
                }
            }
        }

        private static ulong Varint(byte[] message, ref int position)
        {
            ulong value = 0;
            for (var shift = 0; ; shift += 7)
            {
                var next = message[position++];
                value |= (ulong)(next & 0x7F) << shift;
                if ((next & 0x80) == 0)
                {
                    return value;
                }
            }
        }
    }
}
