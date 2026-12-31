---
title: Observability
description: What MerlAIn exports with OpenTelemetry, the names of its services, message content capture and other backends.
---

# Observability

Observability is part of [MerlAIn Core](core/index.md); the search and chat services below come
from [MerlAIn Grimoire](grimoire/index.md).

Compose includes a standalone Aspire Dashboard, off by default. Start it with the stack, then get
its sign-in URL from the logs:

```sh
docker compose --profile dashboard up -d
docker compose logs aspire-dashboard
```

It is then at <http://localhost:18888> (change the port with `ASPIRE_DASHBOARD_PORT`). To keep it on
for every `docker compose` command, set `COMPOSE_PROFILES=dashboard` in `.env`; otherwise, add
`--profile dashboard` to `docker compose down` to remove it too. A dashboard already running from an
earlier version keeps running; remove it with
`docker compose --profile dashboard rm -sf aspire-dashboard`.

The dashboard only listens on the host's loopback interface, and only containers reach its OTLP
receiver. If it is not running, the application keeps working.

## What is exported

The API sends OpenTelemetry traces, metrics and application logs, including the Grimoire, its model
calls and the `search_rules` tool.

Each tool call is logged under `MerlAIn.Api.Agent.ToolCalls` with the call id, round, number of
queries, outcome (`ok`, `no_evidence` or `failed`) and duration. Routine outgoing HTTP and database
command logs are filtered so they don't bury the tool calls.

To see agent telemetry, configure a model and ask a question. Without a model, no agent run is
created.

## Services

The dashboard lists the application as several services, each with a fixed name. Names follow
`MerlAIn.Api.<Capability>` for what the HTTP API does and `MerlAIn.Agent.<Capability>` for what an
agent does ([ADR 0009](planning/adrs/0009-noms-stables-des-services-observabilite.md)):

```text
MerlAIn.Api                    HTTP requests received by the API
├── MerlAIn.Api.Search         calls to the search engine (search, index, replace a book)
└── MerlAIn.Api.Campaign       planned: campaigns
MerlAIn.Agent.*                the agents (a family of names, not a service itself)
├── MerlAIn.Agent.Chat         the Grimoire agent: conversation turns, model calls, tool calls
└── MerlAIn.Agent.Designer     planned: the design agent
```

| Service | Status | Signals |
| --- | --- | --- |
| `MerlAIn.Api` | Emitted | Traces, from the ASP.NET Core instrumentation, and all application logs |
| `MerlAIn.Api.Search` | Emitted | Traces: `search sections`, `index sections`, `replace book sections`; counts and search mode only, never the query |
| `MerlAIn.Agent.Chat` | Emitted | Traces and metrics |
| `MerlAIn.Api.Campaign`, `MerlAIn.Agent.Designer` | Planned | Reserved names, not emitted yet; they appear once something uses them |

The tree is a naming scheme, not a call hierarchy. The services run in one process and share the
trace id of a request, so one trace in the dashboard spans several of them. Application logs,
including the tool-call logs of the agent, all belong to `MerlAIn.Api`: the host's loggers have a
single resource. Each log record carries the trace and span ids of the request or turn that wrote
it.

Each service is its own OpenTelemetry resource, and its `service.instance.id` equals its name.
The SDK would otherwise generate a random instance id at every start, and the dashboard would list
each restart as another resource (`MerlAIn.Api-1a2b3c4d`). A dashboard that already received
telemetry under those random ids keeps listing them until it restarts:

```sh
docker compose restart aspire-dashboard
```

Only one instance of each service runs at a time. If the application is ever scaled to several
replicas, give each a distinct instance id.

To add a service, declare its name in `src/MerlAIn.Api/Telemetry/TelemetryServices.cs`, create its
`ActivitySource` (and `Meter` if it measures) with that name, and list it in `TelemetryExport`. The
API service is the exception: its spans come from the ASP.NET Core instrumentation, not from a
source of its own.

## Message content

By default, messages, tool arguments and results are **not** captured. Exported logs from the agent,
answers, MCP and unhandled-error paths keep only the exception type; other logs, such as import
errors, keep the full exception. For local diagnosis, set this in `.env` and recreate the app:

```ini
OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true
```

Questions, replies, search queries, book passages and error details are then sent to the OTLP
backend. The local dashboard keeps them in memory only; another backend may store them. Tool
arguments and results are never written to the console logs, but console logs keep provider and
tool exception details either way: review who can read them.

## Another backend

Set `OTEL_EXPORTER_OTLP_ENDPOINT` to the backend address **as seen from the app container**, and
optionally `OTEL_EXPORTER_OTLP_PROTOCOL` and `OTEL_EXPORTER_OTLP_HEADERS`. The dashboard keeps its
data in memory and loses it on restart. Outside Compose, telemetry is only exported when
`OTEL_EXPORTER_OTLP_ENDPOINT` is set.
