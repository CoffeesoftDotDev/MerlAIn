using Dapr.Messaging.PublishSubscribe;
using Microsoft.Extensions.Options;

namespace MerlAIn.Api.Books;

/// <summary>The part a process plays in importing books.</summary>
public enum ImportRole
{
    /// <summary>The HTTP API: it hands books over and, in-process, imports them.</summary>
    Api,

    /// <summary>The import worker: it only imports the books handed over through the broker.</summary>
    Worker,
}

/// <summary>Names the process that imports; every lease it takes starts with this name.</summary>
public sealed record ImportIdentity(string Name);

/// <summary>Registers what a process needs to import books, according to its role and to <c>Import__Queue</c>.</summary>
public static class ImportRegistration
{
    // A lease owner is "worker-<instance>/<32 hex digits>" and its column holds 128 characters.
    private const int MaxWorkerInstanceLength = 64;

    /// <summary>
    /// <list type="bullet">
    /// <item><description><c>Api</c> with <c>InProcess</c>: the queue, a consumer that imports and a sweeper.</description></item>
    /// <item><description><c>Api</c> with <c>Dapr</c>: the publisher only.</description></item>
    /// <item><description><c>Worker</c> with <c>Dapr</c>: the publisher (for the sweeper), the subscriber and the sweeper.</description></item>
    /// <item><description><c>Worker</c> with <c>InProcess</c>: refused, there would be nothing to receive.</description></item>
    /// </list>
    /// </summary>
    public static IServiceCollection AddBookImport(this IServiceCollection services, IConfiguration configuration, ImportRole role)
    {
        var queue = configuration.GetValue<ImportQueueKind>("Import:Queue");
        if (role == ImportRole.Worker && queue != ImportQueueKind.Dapr)
        {
            throw new InvalidOperationException(
                "The import worker only imports the books that reach it through the broker: set Import__Queue=Dapr.");
        }

        services.AddOptions<ImportOptions>()
            .Bind(configuration.GetSection("Import"))
            .Validate(o => o.LeaseSeconds >= 3, "Import__LeaseSeconds must be at least 3.")
            .Validate(o => o.RequeueAfterSeconds >= 1, "Import__RequeueAfterSeconds must be positive.")
            .Validate(o => o.SweepIntervalSeconds >= 1, "Import__SweepIntervalSeconds must be positive.")
            .Validate(
                o => o.WorkerInstance.Trim().Length <= MaxWorkerInstanceLength,
                $"Import__WorkerInstance must be at most {MaxWorkerInstanceLength} characters.")
            .ValidateOnStart();

        var instance = configuration["Import:WorkerInstance"];
        services.AddSingleton(new ImportIdentity(role == ImportRole.Api
            ? "api"
            : string.IsNullOrWhiteSpace(instance) ? "worker" : $"worker-{instance.Trim()}"));
        services.AddScoped<BookImporter>();

        if (queue == ImportQueueKind.InProcess)
        {
            services.AddSingleton<InProcessBookImportQueue>();
            services.AddSingleton<IBookImportQueue>(provider => provider.GetRequiredService<InProcessBookImportQueue>());
            services.AddHostedService<InProcessImportConsumer>();
            services.AddHostedService<ImportSweeper>();
            return services;
        }

        services.AddOptions<DaprOptions>()
            .Bind(configuration.GetSection("Dapr"))
            .Validate(
                o => Uri.TryCreate(o.GrpcEndpoint, UriKind.Absolute, out var endpoint) && endpoint.Scheme is "http" or "https",
                "Dapr__GrpcEndpoint must be an http(s) address such as http://localhost:50001.")
            .Validate(o => o.PublishTimeoutSeconds >= 1, "Dapr__PublishTimeoutSeconds must be positive.")
            .Validate(o => o.ResubscribeDelaySeconds > 0, "Dapr__ResubscribeDelaySeconds must be positive.")
            .ValidateOnStart();

        // The endpoint is always bound from the settings: the SDK would otherwise apply its own default after
        // reading DAPR_GRPC_ENDPOINT. AddDaprMessaging and [DaprTopic] are not used: the worker subscribes by itself.
        services.AddSingleton(provider => new DaprPublishSubscribeClientBuilder()
            .UseGrpcEndpoint(provider.GetRequiredService<IOptions<DaprOptions>>().Value.GrpcEndpoint)
            .Build());
        services.AddSingleton<IBookImportQueue, DaprBookImportQueue>();

        if (role == ImportRole.Worker)
        {
            services.AddSingleton<ImportSubscriptionState>();
            services.AddSingleton<IImportMessageHandler, ImportMessageHandler>();
            services.AddSingleton<IImportSubscriptionSource, DaprImportSubscriptionSource>();
            services.AddHostedService<DaprImportSubscriber>();
            services.AddHostedService<ImportSweeper>();
        }

        return services;
    }
}
