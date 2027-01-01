---
title: Troubleshooting
description: Symptoms, causes and fixes for startup, sign-in, import, search and answers.
---

# Troubleshooting

Start with the service state and the logs of the app, of the import worker and of the search
service:

```sh
docker compose ps
docker compose logs app --tail 100
docker compose logs import-worker --tail 100
docker compose logs search --tail 100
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

### The search says "La recherche ne répond pas."

The search, an answer that needs it and the re-index fail with a 503 when the search service, its
sidecar or Meilisearch does not answer. Look at all three:

```sh
docker compose ps search search-dapr meilisearch
docker compose logs search --tail 100
docker compose logs search-dapr --tail 50
```

- The service, its sidecar or Meilisearch is stopped or restarting: run `docker compose up -d`. With
  the service stopped, a call fails in about 2.5 s; after a start, the first call that worked came
  4.7 to 6.4 s later (both measured on Podman), so retry after a few seconds.
- The search worked, then failed for about a minute after you restarted `search-dapr` alone: the
  other sidecars keep its old address for 60 s, and on Podman a restarted container gets a new one,
  so about half of the calls fail until then. Restart `app-dapr` and `import-worker-dapr` (and
  `import-worker-2-dapr`) right after, or wait a minute. This was measured on Podman only; Docker
  may keep the address.
- The call never works, and the log of the caller says `failed with HTTP 500 (ERR_DIRECT_INVOKE)`
  followed by Dapr's own message, which names the cause. If it is a name that cannot be resolved,
  the host may filter multicast, which Dapr's default name resolution (mDNS) needs. Dapr's alpha
  `nameformat` resolver is the way out (a format such as `{appid}-dapr:50002`); it was tried in a
  preliminary test only and is not wired in Compose
  ([local addressing](architecture/first-campaign/dapr-interactions.md#4-local-service-addressing)).
- "La recherche ne répond pas à temps.": a call exceeded its budget, 30 s for a search and 1200 s
  for indexing ([search settings](configuration.md#search-settings)). Look at the logs of the
  service and of Meilisearch.
- "La recherche a refusé la requête (413).": the passages of a book are larger than 64 MiB, and two
  limits apply: the `--max-body-size` of the Dapr sidecars in `compose.yaml` (`app-dapr`,
  `import-worker-dapr`, `import-worker-2-dapr` and `search-dapr`), and the search service's own
  64 MiB (`SearchServiceEndpoints.MaxBodyBytes`), which only a change in the code raises. Raising one
  of them alone does not admit a larger book. Do not go back to Dapr's default of 4 MiB either: a
  5 MB body was refused in a test.
- The same messages come from the engine when it is down or refuses a call, in process or behind
  the service. A log line of the caller that starts with `Search service call` points at Dapr
  (`could not reach the sidecar`, `did not answer within … seconds`, or `failed with HTTP … (ERR_DIRECT_INVOKE)`);
  otherwise read the logs of `search` and `meilisearch`.
- To search without the service, the sidecars and the broker, see
  [running without Dapr](configuration.md#running-without-dapr).

A book imported while the service was down ends `Ready` with a search-index error in its import log:
the import does not wait for the search. Once the search answers again, re-index it with
`POST /api/v1/books/{id}/reindex` ([HTTP API](api.md)). Addressing, budgets and the measured
failures are in [Dapr interactions](architecture/first-campaign/dapr-interactions.md).

### Search finds nothing relevant

- Semantic search needs its embedding model; until it is downloaded, only keyword search works.
- Questions are searched in the book's language: the agent translates, the direct search does not.
- A book imported before headings were recorded has no heading hierarchy, and re-indexing only
  re-splits the stored text. The same file can't be imported again (it is rejected as a duplicate)
  and books can't be deleted yet. Forced OCR reads every page again, but replaces the PDF's text
  layer with OCR text.

### A page is missing from search, or old text is still quoted

Imports made with an earlier version could leave these gaps after a stop or a forced-OCR retry, and
an import that ran while the search service was down leaves them too.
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
