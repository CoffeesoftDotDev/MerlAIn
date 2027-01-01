---
title: Troubleshooting
description: Symptoms, causes and fixes for startup, sign-in, import, search and answers.
---

# Troubleshooting

Start with the service state and the logs of the app and of the import worker:

```sh
docker compose ps
docker compose logs app --tail 100
docker compose logs import-worker --tail 100
```

## MerlAIn Core

### The app doesn't start

- Compose says `Set ... in .env`: a required variable is missing. An `.env` written before the
  import worker existed lacks `VALKEY_PASSWORD`: add it, as in `.env.example`.
- Garage fails to start: `GARAGE_RPC_SECRET` must be exactly 64 hexadecimal characters.
- The build can't reach npm or NuGet: set `NPM_REGISTRY` or `NUGET_SOURCE` to your mirror.

### Sign-in fails

- Sign-in over plain HTTP works only on `localhost`, from the machine that runs MerlAIn. With
  Compose, it also requires the default loopback `MERLAIN_BIND`. From another device, use an HTTPS
  reverse proxy ([configuration](configuration.md#reverse-proxy-and-https)).
- After five attempts in a minute you get a `429`: wait a minute.
- Forgotten password: `docker compose exec app dotnet MerlAIn.Api.dll --admin-reset`.

### The dashboard is missing or empty

The dashboard is optional: start it with `docker compose --profile dashboard up -d`. If it is
empty, check `OTEL_EXPORTER_OTLP_ENDPOINT` and the dashboard logs. Telemetry sent before the
dashboard was ready may be lost.

## MerlAIn Grimoire

### A book stays "En attente" or "Import en cours"

The import runs in the import worker, so look there first:

```sh
docker compose ps import-worker import-worker-dapr valkey
docker compose logs import-worker --tail 100
docker compose logs import-worker-dapr valkey --tail 50
```

- The worker, its sidecar or the broker is stopped or restarting: run `docker compose up -d`. The
  requests wait in the broker, and the worker imports the books once it is back. A book whose worker
  died mid-import is handed back when its lease runs out (two minutes by default) and resumes at the
  next unsaved page.
- The worker is `unhealthy`: its `/health` answers 503 while it is not subscribed to the broker.
  Its logs and the sidecar's tell why: a missing or wrong `VALKEY_PASSWORD`, a sidecar that is down,
  or the broker.
- Nothing is wrong and the book still waits: when a request is lost (the broker's volume was
  deleted, a publish failed, a worker stopped just as the request arrived), the sweeper hands the
  book back once `Import__RequeueAfterSeconds` has passed (five minutes by default).
- The sidecar of a worker that was killed logs `stream closed` or `context canceled` errors for
  the request it was handling. There is nothing to fix: the request is not redelivered, and the
  sweeper hands the book back when its lease runs out.
- To import without the broker, the sidecars and the worker, see
  [running without Dapr](configuration.md#running-without-dapr).

### An import fails or is partial

Open **Journal des imports** next to **+** in the library. It lists OCRed pages, failed pages with
the reason, and retries. Then select **Réessayer les pages en échec**. When the PDF's text layer is
broken, use **Forcer l'OCR sur toutes les pages** under the book's **Détails**.

On the host (outside Compose), OCR needs Tesseract with the `fra` and `eng` data, on `PATH` or set
with `Import__TesseractPath`.

### Every page seems to be OCRed

The import log shows which pages went to OCR. A page is OCRed only when it carries an image and
little or no selectable text, or when forced OCR was chosen; the processed page counter counts all
pages, not only OCRed ones.

### Search finds nothing relevant

- Semantic search needs its embedding model; until it is downloaded, only keyword search works.
- Questions are searched in the book's language: the agent translates, the direct search does not.
- A book imported before headings were recorded has no heading hierarchy, and re-indexing only
  re-splits the stored text. The same file can't be imported again (it is rejected as a duplicate)
  and books can't be deleted yet. Forced OCR reads every page again, but replaces the PDF's text
  layer with OCR text.

### A page is missing from search, or old text is still quoted

Imports made with an earlier version could leave these gaps after a stop or a forced-OCR retry.
Re-index the book with `POST /api/v1/books/{id}/reindex` ([HTTP API](api.md)). It rebuilds the
index from the saved page text; the previous passages stay searchable until the new ones are
written.

### The answer only shows passages

That is the fallback without a model, after a model or tool error or timeout, or when the model did
not search or cited no passage. The notice above the passages says which. For model errors, check
`MODEL_ENDPOINT`, `MODEL_NAME` and credentials, then the app logs.

## Still blocked

Open an [issue](https://github.com/CoffeesoftDotDev/MerlAIn/issues) with the steps, what you
expected, your operating system, Docker or Podman version and the relevant log lines. Remove
secrets, book content and personal data first.
