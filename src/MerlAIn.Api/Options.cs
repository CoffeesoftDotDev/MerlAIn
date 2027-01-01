namespace MerlAIn.Api;

/// <summary>Login and session settings (ADR 0002).</summary>
public sealed class AuthOptions
{
    /// <summary>Allows sign-in over plain HTTP, only for requests made to localhost from this machine.</summary>
    public bool AllowHttpLocalhost { get; set; }

    /// <summary>Host address a container publishes its port on; a non-loopback one disables the HTTP exception.</summary>
    public string PublishedAddress { get; set; } = "";

    /// <summary>Comma-separated proxy IPs or CIDR ranges whose X-Forwarded-* headers are trusted.</summary>
    public string TrustedProxies { get; set; } = "";

    public int SessionDays { get; set; } = 30;
}

/// <summary>S3-compatible storage for the original books (ADR 0001).</summary>
public sealed class StorageOptions
{
    public string Endpoint { get; set; } = "http://localhost:3900";
    public string Region { get; set; } = "garage";
    public string Bucket { get; set; } = "merlain";
    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";

    /// <summary>Uses path-style bucket addressing, enabled by default for Garage.</summary>
    public bool ForcePathStyle { get; set; } = true;
}

/// <summary>Where import requests travel.</summary>
public enum ImportQueueKind
{
    /// <summary>In the API process: nothing else to run (development, tests, a single container).</summary>
    InProcess,

    /// <summary>Through Dapr pub/sub to the import worker (ADR 0010).</summary>
    Dapr,
}

/// <summary>PDF import settings.</summary>
public sealed class ImportOptions
{
    public int MaxFileMegabytes { get; set; } = 500;

    /// <summary>Tesseract executable used for scanned pages.</summary>
    public string TesseractPath { get; set; } = "tesseract";

    /// <summary>Tesseract language codes joined with "+".</summary>
    public string OcrLanguages { get; set; } = "fra+eng";

    public int OcrDpi { get; set; } = 300;
    public int PageTimeoutSeconds { get; set; } = 300;

    /// <summary>How import requests reach the importer.</summary>
    public ImportQueueKind Queue { get; set; } = ImportQueueKind.InProcess;

    /// <summary>How long an importer keeps a book without renewing its lease; it renews three times per period.</summary>
    public int LeaseSeconds { get; set; } = 120;

    /// <summary>How long a book that nobody holds waits before the sweeper republishes it.</summary>
    public int RequeueAfterSeconds { get; set; } = 300;

    /// <summary>Time between two sweeps for books whose request was lost.</summary>
    public int SweepIntervalSeconds { get; set; } = 30;

    /// <summary>Tells the replicas of a worker apart (their telemetry instance id and lease owner); empty for the first. At most 64 characters.</summary>
    public string WorkerInstance { get; set; } = "";
}

/// <summary>Dapr settings used by the import queue when <c>Import__Queue</c> is <c>Dapr</c> (ADR 0010) and by the search client when <c>Search__Transport</c> is <c>Dapr</c> (ADR 0011).</summary>
public sealed class DaprOptions
{
    /// <summary>The pub/sub component the sidecar loads.</summary>
    public string PubSubName { get; set; } = "pubsub";

    public string ImportTopic { get; set; } = "book.import.requested";

    /// <summary>
    /// gRPC address of the sidecar of this process. It is always read from here: the SDK ignores its environment
    /// variable in favour of its own default. In Compose it is the name of the sidecar's service.
    /// </summary>
    public string GrpcEndpoint { get; set; } = "http://localhost:50001";

    /// <summary>
    /// HTTP address of the sidecar of this process, used to invoke the search service. Like <see cref="GrpcEndpoint"/>
    /// it is always read from here, and in Compose it is the name of the sidecar's service: each process calls its own sidecar.
    /// </summary>
    public string HttpEndpoint { get; set; } = "http://localhost:3500";

    /// <summary>Time allowed to hand a request to the broker; a sidecar that is down fails after about 2.5 seconds.</summary>
    public int PublishTimeoutSeconds { get; set; } = 5;

    /// <summary>
    /// Wait before subscribing again after the sidecar or the broker went away. A new subscription must also hold
    /// this long before the worker reports itself subscribed: the SDK hands back a subscription to a sidecar that is
    /// not there and ends it a moment later.
    /// </summary>
    public double ResubscribeDelaySeconds { get; set; } = 3;
}

/// <summary>Where the calls to the search engine go.</summary>
public enum SearchTransportKind
{
    /// <summary>The process calls the engine itself (development, tests, a single container).</summary>
    InProcess,

    /// <summary>Through Dapr service invocation to the search service, which calls the engine (ADR 0011).</summary>
    Dapr,
}

/// <summary>Meilisearch settings (first retrieval option, issue #22 compares before the final choice) and the transport to the search service.</summary>
public sealed class SearchOptions
{
    public string Url { get; set; } = "http://localhost:7700";
    public string ApiKey { get; set; } = "";
    public string Index { get; set; } = "sections";
    public string Embedder { get; set; } = "sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2";
    public double SemanticRatio { get; set; } = 0.5;

    /// <summary>Passages scoring below this ranking score are ignored; set from measurements.</summary>
    public double MinScore { get; set; } = 0.3;

    /// <summary>How a process reaches the search port. The search service itself is the engine and always calls it directly.</summary>
    public SearchTransportKind Transport { get; set; } = SearchTransportKind.InProcess;

    /// <summary>Dapr app id of the search service, used when <see cref="Transport"/> is <c>Dapr</c>.</summary>
    public string ServiceAppId { get; set; } = "merlain-search";

    /// <summary>Time allowed for one query through the search service.</summary>
    public int QueryTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Time allowed for one write through the search service. The engine's own waits add up to 18 minutes (index
    /// creation 1, settings 5, documents task 10, deletion task 2); the rest is the margin for the polling and for
    /// the paged reads of a replace.
    /// </summary>
    public int IndexTimeoutSeconds { get; set; } = 1200;
}

/// <summary>Remote chat model (OpenAI-compatible: Azure AI Foundry, OpenAI, Ollama...).</summary>
public sealed class ModelOptions
{
    public string Endpoint { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>"responses" (default) or "chat" (chat completions).</summary>
    public string Api { get; set; } = "responses";
    public string ApiKey { get; set; } = "";

    // Microsoft Entra client secret, used when no API key is set.
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string Scope { get; set; } = "https://ai.azure.com/.default";

    /// <summary>Time allowed for one agent turn before falling back to the passages.</summary>
    public int TurnTimeoutSeconds { get; set; } = 120;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Endpoint) && !string.IsNullOrWhiteSpace(Name)
        && (!string.IsNullOrWhiteSpace(ApiKey)
            || (!string.IsNullOrWhiteSpace(TenantId) && !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret)));
}
