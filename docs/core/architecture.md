---
title: Core architecture
description: The application host, access control, storage and telemetry that every module relies on.
---

# Core architecture

MerlAIn is one .NET 10 application that serves both the HTTP API and the built React interface.
MerlAIn Core is the part every module relies on. The code is not split by module: Core and
[Grimoire](../grimoire/architecture.md) run in the same process, and `Program.cs` wires both. The
same image also runs as the [import worker](#import-worker) and as the
[search service](#search-service), each in a container of its own.

## Components

```mermaid
flowchart LR
    accTitle: MerlAIn Core components
    accDescr: The web app calls the API with a session cookie. Core authenticates it, keeps the account and sessions in PostgreSQL, hosts the Grimoire module and sends telemetry to the Aspire Dashboard. Grimoire uses PostgreSQL and S3 storage, and reaches Meilisearch only through the search service, which calls it. The API publishes the book import requests to a broker, from which the import worker takes them; the worker uses PostgreSQL and S3 storage, has the search service index the passages, and sends its own telemetry, as does the search service.
    UI[Web app<br/>React] -->|/api/v1 + cookie| API[MerlAIn API<br/>ASP.NET Core]
    API --> AUTH[Account and sessions]
    API --> G[Grimoire module]
    AUTH --> PG[(PostgreSQL)]
    G --> PG
    G --> S3[(Garage or S3)]
    G -->|search, Dapr| SS[Search service<br/>same image]
    SS --> MS[(Meilisearch)]
    API -.->|OTLP| OT[Aspire Dashboard]
    API -->|import requests| BR[(Valkey broker)]
    BR --> W[Import worker<br/>same image]
    W --> PG
    W --> S3
    W -->|index, Dapr| SS
    W -.->|OTLP| OT
    SS -.->|OTLP| OT
```

The diagram shows the Compose default. With `Search__Transport=InProcess` the API and the worker
call Meilisearch themselves and the search service does not run.

| Service | Holds | Used by |
| --- | --- | --- |
| PostgreSQL | Account and sessions; books, page text, import logs and conversations (encrypted with keys in the `app_keys` volume, [ADR 0012](../planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md)) | Core and Grimoire |
| S3 storage (Garage by default) | Original PDF files | Grimoire, with the storage settings of the platform ([ADR 0001](../planning/adrs/0001-stockage-objet-s3.md)) |
| Meilisearch | Searchable passages | Grimoire, through the search service |
| Search service | Nothing: it is the only process that calls Meilisearch, for the API and the import worker, through Dapr service invocation | Grimoire searches and imports ([ADR 0011](../planning/adrs/0011-service-de-recherche-invocation-dapr.md)) |
| Valkey broker | Import requests waiting for a worker, through Dapr pub/sub | Grimoire imports ([ADR 0010](../planning/adrs/0010-worker-import-pub-sub-dapr.md)) |
| Aspire Dashboard | Traces, metrics and logs, in memory | Core |

## Access control

- Every API operation needs a session, except sign-in, session state and the health probe.
- The session cookie is `HttpOnly`, `Secure` and `SameSite=Lax`. Sign-in needs HTTPS, or
  `localhost` from the same machine when `Auth__AllowHttpLocalhost` is `true`.
- Sign-in is limited to five attempts per minute and per address.
- `X-Forwarded-*` headers are only trusted from the proxies in `Auth__TrustedProxies`.

## Startup

EF Core migrations are applied at startup. The `--admin-setup` and `--admin-reset` commands manage
the account and exit. The import worker never migrates: the app owns the schema, and Compose starts
the worker once the app is healthy. The search service has no database and nothing waits for it: a
search that comes too early is answered "unavailable", it does not crash the app.

## Import worker

The import of a book runs in a container of its own, made from the same image and started with
`--import-worker` ([ADR 0010](../planning/adrs/0010-worker-import-pub-sub-dapr.md)). The API
publishes the book's id through [Dapr](https://dapr.io) pub/sub on a Valkey broker, each container
having its own sidecar. The worker takes the request and holds a lease on the book in PostgreSQL
while it imports it; a sweeper hands back the books whose request was lost, so that none stays
`Queued` or `Processing` for good. The worker serves only `/health`, has no sign-in and no API, and
several workers can run side by side. With `Import__Queue=InProcess` the API imports inside its own
process and none of this runs: see [Import worker](../configuration.md#import-worker).

## Search service

The search engine is called from a container of its own, made from the same image and started with
`--search-service` ([ADR 0011](../planning/adrs/0011-service-de-recherche-invocation-dapr.md)). The
API and the import worker reach it through [Dapr](https://dapr.io) service invocation, each through
the sidecar of its own container, under the app id `merlain-search`. It is the only process that
talks to Meilisearch, it holds no database, storage or broker secret, and it has no sign-in and no
public API operation. Every operation is idempotent; when the service cannot answer, the callers
report "La recherche ne répond pas.", as they do when the engine itself is down. With
`Search__Transport=InProcess` (the default outside Compose), each process calls Meilisearch itself
and none of this runs: see [Search service](../configuration.md#search-service). The addressing and
the failure behavior are in [Dapr interactions](../architecture/first-campaign/dapr-interactions.md).

## API contract

Features are operations under `/api/v1`, described by a versioned OpenAPI contract that signed-in
clients can also read at `/openapi/v1.json`. A test fails when the code and the contract differ.
Errors are `application/problem+json`. Only account setup and reset, and the search replay tool,
run as commands on the host ([ADR 0005](../planning/adrs/0005-api-first.md)); `--import-worker` and
`--search-service` only start the application in the role of the worker or of the search service,
and add no operation. The search service has a contract of its own,
`contracts/internal/merlain-search-v1.json`, for the services only: the public contract does not
change.

## Telemetry

Each service exports under a fixed name, see [Observability](../observability.md).

## Code map

| Path | Contents |
| --- | --- |
| `src/MerlAIn.Api/Program.cs` | Composition of both modules: services, authentication, telemetry, routes |
| `src/MerlAIn.Api/Auth/` | Local account, session cookie, admin commands |
| `src/MerlAIn.Api/Data/` | EF Core model and migrations, shared by the modules |
| `src/MerlAIn.Api/Telemetry/` | OpenTelemetry export and service names |
| `web/src/App.tsx` | Sign-in and page layout, with the Grimoire screens |
| `web/index.html` | Splash screen |
| `contracts/` | Versioned contracts: the public API in `openapi/`, the one between the services in `internal/`; the rules are in its `README.md` |
| `compose.yaml`, `Dockerfile` | Deployment |
| `infra/dapr/components/` | Dapr component files of the sidecars: the pub/sub broker and its password source |
| `tests/MerlAIn.Api.Tests/` | API tests of both modules |
