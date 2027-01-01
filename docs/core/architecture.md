---
title: Core architecture
description: The application host, access control, storage and telemetry that every module relies on.
---

# Core architecture

MerlAIn is one .NET 10 application that serves both the HTTP API and the built React interface.
MerlAIn Core is the part every module relies on. The code is not split by module: Core and
[Grimoire](../grimoire/architecture.md) run in the same process, and `Program.cs` wires both. The
same image also runs as the [import worker](#import-worker), in a container of its own.

## Components

```mermaid
flowchart LR
    accTitle: MerlAIn Core components
    accDescr: The web app calls the API with a session cookie. Core authenticates it, keeps the account and sessions in PostgreSQL, hosts the Grimoire module and sends telemetry to the Aspire Dashboard. Grimoire uses PostgreSQL, S3 storage and Meilisearch. The API publishes the book import requests to a broker, from which the import worker takes them; the worker uses the same three stores and sends its own telemetry.
    UI[Web app<br/>React] -->|/api/v1 + cookie| API[MerlAIn API<br/>ASP.NET Core]
    API --> AUTH[Account and sessions]
    API --> G[Grimoire module]
    AUTH --> PG[(PostgreSQL)]
    G --> PG
    G --> S3[(Garage or S3)]
    G --> MS[(Meilisearch)]
    API -.->|OTLP| OT[Aspire Dashboard]
    API -->|import requests| BR[(Valkey broker)]
    BR --> W[Import worker<br/>same image]
    W --> PG
    W --> S3
    W --> MS
    W -.->|OTLP| OT
```

| Service | Holds | Used by |
| --- | --- | --- |
| PostgreSQL | Account and sessions; books, page text and import logs | Core and Grimoire |
| S3 storage (Garage by default) | Original PDF files | Grimoire, with the storage settings of the platform ([ADR 0001](../planning/adrs/0001-stockage-objet-s3.md)) |
| Meilisearch | Searchable passages | Grimoire |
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
the worker once the app is healthy.

## Import worker

The import of a book runs in a container of its own, made from the same image and started with
`--import-worker` ([ADR 0010](../planning/adrs/0010-worker-import-pub-sub-dapr.md)). The API
publishes the book's id through [Dapr](https://dapr.io) pub/sub on a Valkey broker, each container
having its own sidecar. The worker takes the request and holds a lease on the book in PostgreSQL
while it imports it; a sweeper hands back the books whose request was lost, so that none stays
`Queued` or `Processing` for good. The worker serves only `/health`, has no sign-in and no API, and
several workers can run side by side. With `Import__Queue=InProcess` the API imports inside its own
process and none of this runs: see [Import worker](../configuration.md#import-worker).

## API contract

Features are operations under `/api/v1`, described by a versioned OpenAPI contract that signed-in
clients can also read at `/openapi/v1.json`. A test fails when the code and the contract differ.
Errors are `application/problem+json`. Only account setup and reset, and the search replay tool,
run as commands on the host ([ADR 0005](../planning/adrs/0005-api-first.md)); `--import-worker` only
starts the application in the role of the worker, and adds no operation.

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
| `contracts/openapi/` | Versioned API contract |
| `compose.yaml`, `Dockerfile` | Deployment |
| `infra/dapr/components/` | Dapr component files of the sidecars: the pub/sub broker and its password source |
| `tests/MerlAIn.Api.Tests/` | API tests of both modules |
