---
title: Getting started
description: Run MerlAIn with Docker or Podman, create your account and import a first book.
---

# Getting started

This page gets a local instance running with Docker or Podman. You don't need .NET or Node.js for
this. The stack and your account are [MerlAIn Core](core/index.md); importing a book and asking
questions is [MerlAIn Grimoire](grimoire/index.md).

## Requirements

- Git
- Docker with Compose, or Podman with `podman compose`
- Network access for the first build (container images and packages)
- Optional: an OpenAI-compatible chat model, such as an Azure OpenAI deployment

## Run the stack

1. Clone the repository and create your settings file:

   ```sh
   git clone https://github.com/CoffeesoftDotDev/MerlAIn.git
   cd MerlAIn
   cp .env.example .env
   ```

2. Replace every placeholder in `.env` with its own random value. `openssl rand -hex 32` works for
   passwords and keys; `GARAGE_RPC_SECRET` must be 64 hexadecimal characters.
   `GARAGE_DEFAULT_ACCESS_KEY` and `GARAGE_DEFAULT_SECRET_KEY` must match
   `MERLAIN_S3_ACCESS_KEY` and `MERLAIN_S3_SECRET_KEY`.

3. Build and start:

   ```sh
   docker compose up --build -d
   ```

   Besides the data services, this starts the app, an import worker that imports your books, a
   Valkey broker that carries the requests to it, a search service that talks to Meilisearch for the
   two of them, and a [Dapr](https://dapr.io) sidecar for each of the three
   ([import worker](configuration.md#import-worker), [search service](configuration.md#search-service)).

4. Create the single local account. The command reads the password without showing it:

   ```sh
   docker compose exec app dotnet MerlAIn.Api.dll --admin-setup --username mj
   ```

   To change the password later, use `--admin-reset`; it also closes every session.

5. Open <http://localhost:5080> and sign in.

With Podman, replace `docker compose` with `podman compose`. Behind a package mirror, set
`NPM_REGISTRY` or `NUGET_SOURCE` before building.

An `.env` written for an earlier version needs one more line, `VALKEY_PASSWORD`, the password of the
broker (see `.env.example`): without it, Compose refuses every command. To skip the broker, the
sidecars, the worker and the search service, and import inside the app as before, add
`IMPORT_QUEUE=InProcess` to `.env` and start the app alone with `docker compose up -d app`.

## Import a first book

The interface is in French.

1. In the library (**Bibliothèque**), select **+**, choose a PDF (500 MB at most), then select
   **Importer**.
2. Check the suggested title, game, edition and language, then select **Confirmer les
   informations**.
3. Wait for the import to finish. The book shows **En attente** until the import worker takes it,
   then **Import en cours**. The **Journal des imports** button next to **+** shows each book's
   log: pages read by OCR, failed pages and retries.
4. Ask a question in the chat. Select a citation to open the page beside the answer.

The first semantic search may wait for Meilisearch to download its multilingual embedding model;
keyword search works in the meantime.

Only import books you are allowed to use. MerlAIn's licence does not cover game content.

## Add a model (optional)

Without a model you still get the retrieved passages. To get an interpreted answer, set
`MODEL_ENDPOINT`, `MODEL_NAME` and credentials in `.env`, then run `docker compose up -d`. See
[Configuration](configuration.md#remote-model).

## Stop or reset

```sh
docker compose down     # stops the containers, keeps your data
docker compose down -v  # permanently deletes accounts, books, index and queued imports
```

There is no built-in backup: see [persistent data](configuration.md#persistent-data).

## Next steps

- Try the [workflows](workflows.md).
- [Configure](configuration.md) the model, storage and reverse proxy.
- Fix a problem with [troubleshooting](troubleshooting.md).
- Understand the [Core](core/architecture.md) and [Grimoire](grimoire/architecture.md)
  architecture before changing it.
- [Contribute](contributing.md) a fix or an idea.
