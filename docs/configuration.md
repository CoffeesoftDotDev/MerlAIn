---
title: Configuration
description: Compose variables, remote model, application settings, storage, reverse proxy and data.
---

# Configuration

Compose reads `.env`. Changing it requires recreating the containers: `docker compose up -d`.
Settings belong to [MerlAIn Core](core/index.md) or to [MerlAIn Grimoire](grimoire/index.md).

## Compose variables

| Variable | Module | Default | Purpose |
| --- | --- | --- | --- |
| `POSTGRES_USER`, `POSTGRES_DB` | Core | `merlain` | Database user and name |
| `POSTGRES_PASSWORD` | Core | required | Database password |
| `MEILI_MASTER_KEY` | Grimoire | required | Meilisearch key, 16 characters or more |
| `VALKEY_PASSWORD` | Core | required | Password of the Valkey broker that carries the import requests; the broker and the Dapr sidecars read it. An `.env` written before the import worker existed must gain it |
| `IMPORT_QUEUE` | Core | `Dapr` | `InProcess` makes the app import the books itself, and search in-process too unless `SEARCH_TRANSPORT` says otherwise: no broker, sidecar, worker or search service is needed ([Running without Dapr](#running-without-dapr)) |
| `SEARCH_TRANSPORT` | Grimoire | follows `IMPORT_QUEUE` (`Dapr`) | `Dapr` sends the searches and the index writes to the search service, `InProcess` makes each process call Meilisearch itself ([Search service](#search-service)) |
| `MERLAIN_BIND` | Core | `127.0.0.1` | Host interface the app port is published on |
| `MERLAIN_PORT` | Core | `5080` | Published app port |
| `MERLAIN_TRUSTED_PROXIES` | Core | empty | Proxy IPs or CIDR ranges whose `X-Forwarded-*` headers are trusted |
| `MERLAIN_S3_ACCESS_KEY`, `MERLAIN_S3_SECRET_KEY` | Core | required | Object storage keys |
| `MERLAIN_S3_ENDPOINT`, `_REGION`, `_BUCKET`, `_FORCE_PATH_STYLE` | Core | bundled Garage | Object storage location and addressing style |
| `GARAGE_RPC_SECRET`, `GARAGE_ADMIN_TOKEN`, `GARAGE_DEFAULT_ACCESS_KEY`, `GARAGE_DEFAULT_SECRET_KEY` | Core | required | Secrets and default key of the bundled Garage node |
| `GARAGE_DEFAULT_BUCKET` | Core | `merlain` | Bucket created by the bundled Garage node |
| `NPM_REGISTRY`, `NUGET_SOURCE` | Core | public feeds | Package mirrors used while building the image |
| `ASPIRE_DASHBOARD_PORT` | Core | `18888` | Published dashboard port |
| `COMPOSE_PROFILES` | Core | empty | `dashboard` starts the Aspire Dashboard and `workers` the second import worker with the stack (comma-separated) |
| `OTEL_*` | Core | Aspire | Telemetry export, see [Observability](observability.md) |

## Remote model

Used by MerlAIn Grimoire.

| Variable | Value |
| --- | --- |
| `MODEL_ENDPOINT` | OpenAI-compatible base URL. Azure OpenAI: `https://<resource>.openai.azure.com/openai/v1/` |
| `MODEL_NAME` | Model name; for Azure OpenAI, the deployment name |
| `MODEL_API` | `responses` (default) or `chat` (chat completions) |
| `MODEL_API_KEY` | API key, or leave it empty and use an application registration |
| `MODEL_TENANT_ID`, `MODEL_CLIENT_ID`, `MODEL_CLIENT_SECRET` | Application registration with access to the model resource |
| `MODEL_SCOPE` | Token scope, `https://ai.azure.com/.default` by default |

The model receives your questions and the retrieved book excerpts. One agent turn is bounded by
`Model__TurnTimeoutSeconds` (120 by default); past it, the passages are shown without
interpretation.

## Import worker

Used by MerlAIn Grimoire. The app stores an uploaded PDF and publishes the book's id; the
`import-worker` service, the app's image started with `--import-worker`, imports the book. The
request travels through a [Dapr](https://dapr.io) pub/sub component backed by the `valkey` broker,
and each of the two services has its own Dapr sidecar (`app-dapr`, `import-worker-dapr`). Nothing
of this is published on the host. A book is imported by one worker at a time: it holds a lease in
the database, renewed while the worker is alive, and a sweeper hands back the books whose request
was lost or whose worker died. The worker serves only `/health`, runs no migration and has no
sign-in. The design is in [ADR 0010](planning/adrs/0010-worker-import-pub-sub-dapr.md) (in French).

The app and the workers use one image: after changing the code, rebuild them together with
`docker compose up --build -d app import-worker` (and `import-worker-2` if you use it). The
[search service](#search-service) uses that image too: add `search` to the command.

### Several workers

`docker compose --profile workers up -d` (or `COMPOSE_PROFILES=workers`) adds a second worker,
`import-worker-2`, with its own sidecar. Both sidecars use the same Dapr app id, so the broker
shares the requests between the two workers, and the lease lets only one of them import a given book.
For a third worker, copy the `import-worker-2` and `import-worker-2-dapr` services in
`compose.yaml` under new names, and give the copy its own `Import__WorkerInstance`, its own sidecar
in `Dapr__GrpcEndpoint` and `depends_on`. Do not use `--scale`: each worker needs a sidecar and an
instance name of its own.

### Running without Dapr

Set `IMPORT_QUEUE=InProcess` in `.env`, then start only the app:

```sh
docker compose up -d app
```

The app then imports the books itself, one at a time, and resumes the unfinished ones when it
starts, as it did before the worker existed. The search follows: `SEARCH_TRANSPORT` takes the value
of `IMPORT_QUEUE`, so the app calls Meilisearch itself. No broker, sidecar, worker or search service
starts, although `VALKEY_PASSWORD` must still be set because Compose reads the whole file. Stop them
if they were already running, and the second worker's pair (`import-worker-2 import-worker-2-dapr`)
too if you started it:

```sh
docker compose stop import-worker import-worker-dapr app-dapr valkey search search-dapr
```

A run of the API on the host imports and searches in-process unless `Import__Queue` and
`Search__Transport` say `Dapr`. To go back, remove the line and run `docker compose up -d`.

### Settings

None of these is passed through by `compose.yaml` except `Import__Queue`, `Import__WorkerInstance`
and `Dapr__GrpcEndpoint`. An *importer* is whatever runs the imports: a worker, or the app when it
imports in-process. For the other settings, see [Application settings](#application-settings).

| Setting | Applies to | Default | Purpose |
| --- | --- | --- | --- |
| `Import__Queue` | app, workers | `InProcess` (Compose: `Dapr`) | Where import requests travel: `InProcess` or `Dapr`. A worker needs `Dapr` |
| `Import__LeaseSeconds` | importers | `120` | How long an importer keeps a book without renewing its lease; it renews three times per period. 3 or more |
| `Import__RequeueAfterSeconds` | app, importers | `300` | How long a book that nobody holds waits before the sweeper hands it back; also the lease given to a book at upload and retry |
| `Import__SweepIntervalSeconds` | importers | `30` | Time between two sweeps for books whose request was lost |
| `Import__WorkerInstance` | workers | empty | Tells the replicas apart: lease owner and telemetry instance id (`MerlAIn.Worker.Import-<value>`). Distinct for every worker, at most 64 characters; `2` for `import-worker-2` |
| `Dapr__GrpcEndpoint` | app, workers | `http://localhost:50001` | gRPC address of the container's sidecar, an `http://` or `https://` URL. Compose sets it to the sidecar of each service |
| `Dapr__PubSubName` | app, workers | `pubsub` | Name of the pub/sub component, defined in `infra/dapr/components/pubsub.yaml` |
| `Dapr__ImportTopic` | app, workers | `book.import.requested` | Topic of the import requests, the same on both sides |
| `Dapr__PublishTimeoutSeconds` | app, workers | `5` | Time allowed to hand a request to the broker. A failed publish never fails an upload |
| `Dapr__ResubscribeDelaySeconds` | workers | `3` | Wait before subscribing again when the subscription is lost; the worker's `/health` answers 503 until a subscription has held that long |

## Search service

Used by MerlAIn Grimoire. The search engine, Meilisearch, is reached through a service of its own:
`search`, the app's image started with `--search-service`, with its Dapr sidecar `search-dapr` (Dapr
app id `merlain-search`). The app and the import workers call it through the sidecar of their own
container. It is the only container that talks to Meilisearch, it holds no database, storage or
broker secret, and nothing of it is published on the host. Nothing waits for it at start: a search
that comes too early is answered "La recherche ne répond pas.", it does not crash the app. The
decision and its measurements are in
[ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md) (in French), the addressing
and the failure behavior in
[Dapr interactions](architecture/first-campaign/dapr-interactions.md). After changing the code,
rebuild it with the app: `docker compose up --build -d app search`.

`SEARCH_TRANSPORT=InProcess` in `.env` makes the app and the workers call Meilisearch themselves
while the import still goes through Dapr: the `search` and `search-dapr` containers then start for
nothing, so stop them (`docker compose stop search search-dapr`). The other way round,
`IMPORT_QUEUE=InProcess` with `SEARCH_TRANSPORT=Dapr` searches through `app-dapr`, which
`docker compose up -d app` does not start: start the whole stack instead.

### Search settings

Compose passes `Search__Url` and `Search__ApiKey` (from `MEILI_MASTER_KEY`), `Search__Transport` and
`Dapr__HttpEndpoint`; add the others to the service they apply to, like the
[application settings](#application-settings).

| Setting | Applies to | Default | Purpose |
| --- | --- | --- | --- |
| `Search__Transport` | app, workers | `InProcess` (Compose: `Dapr`, following `IMPORT_QUEUE`) | How a process reaches the search: `InProcess` calls Meilisearch itself, `Dapr` invokes the search service through the sidecar. The search service itself stays `InProcess`: it refuses to start with `Dapr` |
| `Search__ServiceAppId` | app, workers | `merlain-search` | Dapr app id of the search service: letters, digits and hyphens |
| `Search__QueryTimeoutSeconds` | app | `30` | Time allowed for one search through the service; past it the search answers "La recherche ne répond pas à temps." |
| `Search__IndexTimeoutSeconds` | app, workers | `1200` | Time allowed for one index write through the service; the engine's own waits add up to 18 minutes |
| `Dapr__HttpEndpoint` | app, workers | `http://localhost:3500` | HTTP address of the container's own sidecar, an `http://` or `https://` URL, used to invoke the search service. Compose sets it to the sidecar of each service |

A search call carries the passages of a whole book when it indexes or replaces one, so two body
limits apply. Every sidecar on the way (`app-dapr`, `import-worker-dapr`, `import-worker-2-dapr` and
`search-dapr`) runs with `--max-body-size 64Mi` in `compose.yaml`, because Dapr refuses bodies over
4 Mi by default (a 5 MB body was refused in a test). The search service itself accepts up to 64 MiB
per call (`SearchServiceEndpoints.MaxBodyBytes`), which only a change in the code raises. A body
over 64 MiB ends with "La recherche a refusé la requête (413).", and raising one limit alone does
not admit a larger book.

## Application settings

The API and the import worker also read standard ASP.NET configuration, using `__` for nesting.
These settings are not passed through by `compose.yaml`: add them to the service they apply to (for
instance with a `compose.override.yaml`) or set them when you run the API on the host.
`Import__MaxFileMegabytes` is read by the app; the OCR settings (`Import__TesseractPath`,
`Import__OcrLanguages`, `Import__OcrDpi`, `Import__PageTimeoutSeconds`) by whatever imports the
books, so by the import workers. The lease, sweep and `Dapr__*` settings are in
[Import worker](#settings). With the Dapr transport, the search service reads the engine settings
(`Search__Index`, `Search__Embedder` and `Search__SemanticRatio`) and the app reads `Search__MinScore`,
so set each one on that service; the transport settings are in [Search settings](#search-settings).

| Setting | Module | Default | Purpose |
| --- | --- | --- | --- |
| `Auth__SessionDays` | Core | `30` | Session lifetime |
| `Import__MaxFileMegabytes` | Grimoire | `500` | Largest accepted PDF |
| `Import__TesseractPath` | Grimoire | `tesseract` | Tesseract executable |
| `Import__OcrLanguages` | Grimoire | `fra+eng` | Tesseract language codes joined with `+` |
| `Import__OcrDpi` | Grimoire | `300` | Rendering resolution before OCR |
| `Import__PageTimeoutSeconds` | Grimoire | `300` | Time limit for one OCR page |
| `Search__Index` | Grimoire | `sections` | Meilisearch index name |
| `Search__Embedder` | Grimoire | `sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2` | Hugging Face model used for semantic search |
| `Search__SemanticRatio` | Grimoire | `0.5` | Weight of semantic ranking in hybrid search |
| `Search__MinScore` | Grimoire | `0.3` | Passages ranked below this score are ignored |
| `Model__TurnTimeoutSeconds` | Grimoire | `120` | Time limit for one agent turn |

MerlAIn supports French and English books. Another language needs code changes (the API only
accepts `fr` and `en`), its Tesseract data in the image and possibly another embedding model.

## Other S3-compatible storage

Set `MERLAIN_S3_ENDPOINT`, `MERLAIN_S3_REGION`, `MERLAIN_S3_BUCKET`, `MERLAIN_S3_ACCESS_KEY` and
`MERLAIN_S3_SECRET_KEY`. Garage still starts with the default stack but is no longer used.

## Reverse proxy and HTTPS

The app is published on `127.0.0.1` only, as is the optional Aspire Dashboard; PostgreSQL,
Meilisearch, Garage, the Valkey broker, the Dapr sidecars, the search service and the import workers
are not published.
To reach MerlAIn from a tablet, put an HTTPS reverse proxy in front of the app:

- Same host: keep the loopback bind and set `MERLAIN_TRUSTED_PROXIES` to the proxy's address as the
  app sees it. With Docker's bridge network, this is usually the Compose network gateway rather than
  `127.0.0.1`.
- Other host: set `MERLAIN_BIND` to an interface only the proxy can reach, filter the port to the
  proxy address, and protect the hop with TLS, a tunnel or a trusted network.

Don't expose the app over plain HTTP, and don't publish the internal services. Sign-in over plain
HTTP is refused as soon as `MERLAIN_BIND` is not a loopback address. If you run the image without
Compose, set `Auth__PublishedAddress` to the host address the port is published on, or use HTTPS.

## Persistent data

| Volume | Module | Contents |
| --- | --- | --- |
| `postgres_data` | Core and Grimoire | Accounts, sessions, books, page text, import logs and conversations (encrypted, kept 30 days) |
| `app_keys` | Grimoire | Keys that decrypt the conversations; only the app mounts it |
| `meilisearch_data` | Grimoire | Search index |
| `garage_metadata` | Core | Garage metadata and object index |
| `garage_data` | Core | Stored files: today, Grimoire's original PDFs |
| `garage_snapshots` | Core | Garage metadata snapshots |
| `valkey_data` | Core | Import requests waiting in the broker; if they are lost, the sweeper hands the unfinished books back |

`docker compose down` keeps these volumes; `docker compose down -v` deletes them. No backup or
restore procedure is provided: the host operator owns backups
([ADR 0004](planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md)). Back up `app_keys` with the
database: without the keys, restored conversations can't be read.

The app encrypts each conversation with ASP.NET Core Data Protection, per account
([ADR 0012](planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md)). Outside Compose,
set `DataProtection__KeysDirectory` to keep the keys in a folder of your choice; otherwise ASP.NET
Core's default location is used.
