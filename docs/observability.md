---
title: Observability
description: What MerlAIn exports with OpenTelemetry, message content capture and other backends.
---

# Observability

Compose includes a standalone Aspire Dashboard at <http://localhost:18888> (change it with
`ASPIRE_DASHBOARD_PORT`). Get its sign-in URL from the logs:

```sh
docker compose logs aspire-dashboard
```

The dashboard only listens on the host's loopback interface, and only containers reach its OTLP
receiver. If it is stopped, the application keeps working.

## What is exported

The API sends OpenTelemetry traces, metrics and application logs, including the Grimoire, its model
calls and the `search_rules` tool.

Each tool call is logged under `MerlAIn.Api.Agent.ToolCalls` with the call id, round, number of
queries, outcome (`ok`, `no_evidence` or `failed`) and duration. Routine outgoing HTTP and database
command logs are filtered so they don't bury the tool calls.

To see agent telemetry, configure a model and ask a question. Without a model, no agent run is
created.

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
