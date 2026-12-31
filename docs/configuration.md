---
title: Configuration
description: Compose variables, remote model, application settings, storage, reverse proxy and data.
---

# Configuration

Compose reads `.env`. Changing it requires recreating the containers: `docker compose up -d`.

## Compose variables

| Variable | Default | Purpose |
| --- | --- | --- |
| `POSTGRES_USER`, `POSTGRES_DB` | `merlain` | Database user and name |
| `POSTGRES_PASSWORD` | required | Database password |
| `MEILI_MASTER_KEY` | required | Meilisearch key, 16 characters or more |
| `MERLAIN_BIND` | `127.0.0.1` | Host interface the app port is published on |
| `MERLAIN_PORT` | `5080` | Published app port |
| `MERLAIN_TRUSTED_PROXIES` | empty | Proxy IPs or CIDR ranges whose `X-Forwarded-*` headers are trusted |
| `MERLAIN_S3_ACCESS_KEY`, `MERLAIN_S3_SECRET_KEY` | required | Object storage keys |
| `MERLAIN_S3_ENDPOINT`, `_REGION`, `_BUCKET`, `_FORCE_PATH_STYLE` | bundled Garage | Object storage location and addressing style |
| `GARAGE_RPC_SECRET`, `GARAGE_ADMIN_TOKEN`, `GARAGE_DEFAULT_ACCESS_KEY`, `GARAGE_DEFAULT_SECRET_KEY` | required | Secrets and default key of the bundled Garage node |
| `GARAGE_DEFAULT_BUCKET` | `merlain` | Bucket created by the bundled Garage node |
| `NPM_REGISTRY`, `NUGET_SOURCE` | public feeds | Package mirrors used while building the image |
| `ASPIRE_DASHBOARD_PORT` | `18888` | Published dashboard port |
| `OTEL_*` | Aspire | Telemetry export, see [Observability](observability.md) |

## Remote model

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

## Application settings

The API also reads standard ASP.NET configuration, using `__` for nesting. These settings are not
passed through by `compose.yaml`: add them to the `app` service (for instance with a
`compose.override.yaml`) or set them when you run the API on the host.

| Setting | Default | Purpose |
| --- | --- | --- |
| `Auth__SessionDays` | `30` | Session lifetime |
| `Import__MaxFileMegabytes` | `500` | Largest accepted PDF |
| `Import__TesseractPath` | `tesseract` | Tesseract executable |
| `Import__OcrLanguages` | `fra+eng` | Tesseract language codes joined with `+` |
| `Import__OcrDpi` | `300` | Rendering resolution before OCR |
| `Import__PageTimeoutSeconds` | `300` | Time limit for one OCR page |
| `Search__Index` | `sections` | Meilisearch index name |
| `Search__Embedder` | `sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2` | Hugging Face model used for semantic search |
| `Search__SemanticRatio` | `0.5` | Weight of semantic ranking in hybrid search |
| `Search__MinScore` | `0.3` | Passages ranked below this score are ignored |
| `Model__TurnTimeoutSeconds` | `120` | Time limit for one agent turn |

MerlAIn supports French and English books. Another language needs code changes (the API only
accepts `fr` and `en`), its Tesseract data in the image and possibly another embedding model.

## Other S3-compatible storage

Set `MERLAIN_S3_ENDPOINT`, `MERLAIN_S3_REGION`, `MERLAIN_S3_BUCKET`, `MERLAIN_S3_ACCESS_KEY` and
`MERLAIN_S3_SECRET_KEY`. Garage still starts with the default stack but is no longer used.

## Reverse proxy and HTTPS

The app and the Aspire Dashboard are published on `127.0.0.1` only; PostgreSQL, Meilisearch and
Garage are not published. To reach MerlAIn from a tablet, put an HTTPS reverse proxy in front of
the app:

- Same host: keep the loopback bind and set `MERLAIN_TRUSTED_PROXIES` to the proxy's address as the
  app sees it. With Docker's bridge network, this is usually the Compose network gateway rather than
  `127.0.0.1`.
- Other host: set `MERLAIN_BIND` to an interface only the proxy can reach, filter the port to the
  proxy address, and protect the hop with TLS, a tunnel or a trusted network.

Don't expose the app over plain HTTP, and don't publish the internal services.

## Persistent data

| Volume | Contents |
| --- | --- |
| `postgres_data` | Accounts, sessions, books, page text and import logs |
| `meilisearch_data` | Search index |
| `garage_metadata` | Garage metadata and object index |
| `garage_data` | Original PDF files |
| `garage_snapshots` | Garage metadata snapshots |

`docker compose down` keeps these volumes; `docker compose down -v` deletes them. No backup or
restore procedure is provided: the host operator owns backups
([ADR 0004](planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md)).
