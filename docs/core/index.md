---
title: MerlAIn Core
description: The mandatory module. Sign-in, web application, HTTP API, storage, deployment and diagnostics.
---

# MerlAIn Core

MerlAIn Core is the default, mandatory module: what every installation needs before any feature
module. [MerlAIn Grimoire](../grimoire/index.md), the rulebook module, runs on it.

## What it provides

| Capability | Today |
| --- | --- |
| Account and sign-in | One local account, created and reset from the command line; passwords of 10 characters or more; 30-day sessions; five sign-in attempts per minute |
| Web application | Splash screen, sign-in and page layout, in French |
| HTTP API | Features under `/api/v1`, with a versioned OpenAPI contract and `problem+json` errors |
| Storage | PostgreSQL for data, S3-compatible object storage for files (Garage by default) |
| Deployment | Docker or Podman Compose; only the app is published, on loopback by default (plus the diagnostics dashboard when enabled) |
| Background work | The book import runs in a worker container of the same image, fed through Dapr pub/sub on a Valkey broker, and the search engine is called from a search service of the same image through Dapr service invocation; an in-process mode needs neither |
| Diagnostics | `/health`, optional capabilities at `/api/v1/status`, and OpenTelemetry to an optional Aspire Dashboard |

## What it does not provide yet

- Several accounts, roles or an external identity provider.
- HTTPS: put your own reverse proxy in front of it.
- Backup and restore: the host operator owns them.
- Turning modules on or off. Core and Grimoire are a product boundary; the code ships as one
  application.

## Go further

- Run it with [Getting started](../getting-started.md).
- Set it up with [Configuration](../configuration.md) and [Observability](../observability.md).
- Understand it with [Core architecture](architecture.md).
- Read its requirements and decisions in [Core records](records.md).
