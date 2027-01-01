<div align="center">

# MerlAIn

[Documentation](https://coffeesoftdotdev.github.io/MerlAIn/) · [OpenAPI Spec](https://coffeesoftdotdev.github.io/MerlAIn/api-reference.html) · [Contributing](CONTRIBUTING.md)

</div>

MerlAIn is a self-hostable, modular assistant for tabletop role-playing:

| Module | Role | Documentation |
| --- | --- | --- |
| **MerlAIn Core** (mandatory) | Sign-in, web application, HTTP API, storage, deployment and diagnostics | [Core](https://coffeesoftdotdev.github.io/MerlAIn/core/index.html) |
| **MerlAIn Grimoire** | Rulebooks: import your PDFs, ask, and get answers quoted from the page | [Grimoire](https://coffeesoftdotdev.github.io/MerlAIn/grimoire/index.html) |

Grimoire is the only feature module so far. Its first milestone is a tablet-friendly chat that
answers from imported PDFs and opens the cited page beside the conversation. The split is a product
boundary: the code ships as one application.

The initial application is .NET 10 and React/Vite. Compose runs PostgreSQL, Meilisearch, Garage
(S3-compatible storage), the app and a separate import worker (fed through [Dapr](https://dapr.io)
pub/sub on a Valkey broker), plus an optional Aspire Dashboard for diagnostics. PDF extraction uses
PdfPig; scanned pages are rendered with PDFium and OCRed locally with Tesseract (`fra` and `eng`).
The optional chat model uses an OpenAI-compatible endpoint. DevUI is not required: the browser app
and authenticated API are the user-facing interfaces.

## Run locally

1. Copy `.env.example` to `.env`.
2. Replace each placeholder with a unique value. For example, use `openssl rand -hex 32` for
   passwords and keys; `GARAGE_RPC_SECRET` must be 64 hexadecimal characters.
3. Build and start the stack:

   ```sh
   docker compose up --build -d
   ```

4. Create the one local account. The command prompts for a password without echoing it:

   ```sh
   docker compose exec app dotnet MerlAIn.Api.dll --admin-setup --username mj
   ```

   To change the password later, use `--admin-reset`; this also closes all active sessions:

   ```sh
   docker compose exec app dotnet MerlAIn.Api.dll --admin-reset
   ```

5. Open <http://localhost:5080> and sign in.

The app port is bound to `127.0.0.1` by default; PostgreSQL, Meilisearch, Garage S3, Garage
administration, the Valkey broker and the Dapr sidecars are not published on the host. For a proxy
on the same host, keep the loopback bind
and configure `MERLAIN_TRUSTED_PROXIES` with the proxy's direct IP. If the proxy is on another
host, set `MERLAIN_BIND` to an interface reachable only by that proxy and filter the app port to
the proxy address. HTTPS terminates at the reverse proxy; protect the proxy-to-app hop with TLS
or a tunnel, or use a trusted network with the app port filtered to the proxy. Configure only the
proxy's direct address as trusted so forwarded headers from other sources are ignored. Do not
expose the app over plain HTTP or publish internal services. Sign-in over plain HTTP works only on
`localhost` while the app port stays published on loopback.

Meilisearch may download its multilingual embedding model when semantic search is first
initialized. Where `npm` or NuGet public feeds are unreachable from the build, set `NPM_REGISTRY`
or `NUGET_SOURCE` to your mirror before building.

An `.env` created before the import worker existed needs one more line, `VALKEY_PASSWORD` (see
`.env.example`): without it, Compose refuses every command. After changing the code, rebuild the app
and the worker together, because they share one image:
`docker compose up --build -d app import-worker`.

### Remote model (optional)

Without a model, rulebook consultation and retrieved passages remain available without generated
interpretation. To enable it, set these in `.env`, then run `docker compose up -d`:

| Variable | Value |
| --- | --- |
| `MODEL_ENDPOINT` | OpenAI-compatible base URL. For Azure OpenAI: `https://<resource>.openai.azure.com/openai/v1/` |
| `MODEL_NAME` | Model name. For Azure OpenAI: the deployment name |
| `MODEL_API` | `responses` (default) or `chat` |
| `MODEL_API_KEY` | API key, or leave empty and use an application registration |
| `MODEL_TENANT_ID`, `MODEL_CLIENT_ID`, `MODEL_CLIENT_SECRET` | Application registration with access to the model resource |
| `MODEL_SCOPE` | Token scope, `https://ai.azure.com/.default` by default |

The model receives your questions and retrieved book excerpts. The agent splits a question into up
to four searches in one tool call, and the answer lists the queries it ran.
`Model__TurnTimeoutSeconds` (default 120) bounds one model turn; past it, the retrieved passages
are shown.

Conversations are not stored: they stay in server memory for the sign-in session and disappear at
sign-out, session expiry or restart.

### Indexing

Imported pages are split at heading levels 1 to 3, taken from the PDF bookmarks (font sizes when
there are none, line heights for scanned pages), and each indexed passage keeps its `h1`, `h2` and
`h3` titles. Re-indexing only re-splits the stored page text, so a book imported before this change
keeps no hierarchy; the same file cannot be imported again.

OCR runs only on pages that carry an image and little or no selectable text, so most pages are read
from the text layer. The **Journal des imports** button next to **+** in the library lists every book
with its import log: OCRed pages, failed pages with the reason, and retries. Books imported before
the log existed have no entries until they are imported or retried again.

### Import worker

Importing a book can take minutes (OCR), so it runs in its own container. The app stores the PDF
and publishes the book's id through [Dapr](https://dapr.io) pub/sub on a Valkey broker (the
open-source fork of Redis, with the same protocol); the `import-worker` container receives the
request and imports the book. Each of the two has a Dapr sidecar (`app-dapr`, `import-worker-dapr`).
The broker is protected by `VALKEY_PASSWORD`, keeps its requests in the `valkey_data` volume, and
neither it nor the sidecars publish a port. The design is in
[ADR 0010](docs/planning/adrs/0010-worker-import-pub-sub-dapr.md) (in French).

- The worker is the app's image started with `--import-worker`: it serves only `/health`, runs no
  migration and has no sign-in or API. Its logs and traces are under `MerlAIn.Worker.Import`.
- An upload succeeds even if the broker or the worker is down: the book stays `Queued` (**En
  attente** in the interface), and a worker imports it once it is back. A book whose worker died
  mid-import goes back to the queue once its lease has run out (`Import__LeaseSeconds`, two minutes
  by default) and resumes at the next unsaved page.
- To import with two workers, run `docker compose --profile workers up -d`. `import-worker-2` and
  its own sidecar share the requests with the first pair, and a database lease lets only one of
  them import a given book. For a third worker, copy the `import-worker-2` and `import-worker-2-dapr`
  services in `compose.yaml`, then change their names, `Import__WorkerInstance` and the sidecar
  address.
- To run without Dapr, set `IMPORT_QUEUE=InProcess` in `.env` and start the app alone with
  `docker compose up -d app`: it imports inside its own process, with no broker, sidecar or worker.
  `VALKEY_PASSWORD` stays required, as Compose reads the whole file. A run on the host
  (`dotnet run`) imports in-process by default.

## Agent diagnostics

Compose includes a standalone Aspire Dashboard, off by default. Run
`docker compose --profile dashboard up -d` to start it at <http://localhost:18888> (or set
`COMPOSE_PROFILES=dashboard` in `.env`), and obtain its sign-in URL from
`docker compose logs aspire-dashboard`. The UI is bound to the host's loopback interface; the OTLP
receiver is only reachable by containers on the Compose network. No Aspire AppHost is required. If
the dashboard is not running, the application continues to work.

The API exports OpenTelemetry traces, metrics and application logs, including the Grimoire, its
model calls and its search tool. Each tool call is logged under the
`MerlAIn.Api.Agent.ToolCalls` category (structured logs in the dashboard) with the tool, call id,
tool round, number of queries, outcome (`ok`, `no_evidence` or `failed`) and duration. Routine
outgoing HTTP and database command logs are not exported (only their warnings and errors), so
they do not bury the tool calls.

By default, message content, tool arguments and results are not captured, and exported agent,
answer, MCP and unhandled-error logs keep only the exception type. Set
`OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true` in `.env` to see them: questions,
replies, search queries, book passages and error details are then sent to the OTLP backend (the
local dashboard keeps them in memory only; another backend may store them). Arguments and results,
logged under `MerlAIn.Api.Agent.ToolContent`, are never written to the console logs. Use it for
local diagnosis only. Console logs keep provider and tool exception details either way, so review
access to them accordingly, and avoid Debug logging for the search gateway: its queries derive
from conversations.

### Services

The dashboard lists the application as several services, each with a fixed name. Names follow
`MerlAIn.Api.<Capability>` for what the HTTP API does, `MerlAIn.Agent.<Capability>` for what an
agent does and `MerlAIn.Worker.<Capability>` for what a background worker does
([ADR 0009](docs/planning/adrs/0009-noms-stables-des-services-observabilite.md)):

```text
MerlAIn.Api                    HTTP requests received by the API
├── MerlAIn.Api.Search         calls to the search engine (search, index, replace a book)
└── MerlAIn.Api.Campaign       planned: campaigns
MerlAIn.Agent.*                the agents (a family of names, not a service itself)
├── MerlAIn.Agent.Chat         the Grimoire agent: conversation turns, model calls, tool calls
└── MerlAIn.Agent.Designer     planned: the design agent
MerlAIn.Worker.*               the background workers (a family of names, not a service itself)
└── MerlAIn.Worker.Import      the book imports received from the broker, one instance id per replica
```

| Service | Status | Signals |
| --- | --- | --- |
| `MerlAIn.Api` | Emitted | Traces, from the ASP.NET Core instrumentation, and all application logs |
| `MerlAIn.Api.Search` | Emitted | Traces: `search sections`, `index sections`, `replace book sections`; counts and search mode only, never the query |
| `MerlAIn.Agent.Chat` | Emitted | Traces and metrics |
| `MerlAIn.Worker.Import` | Emitted | Traces: one `import book` span per import and the indexing calls it makes; all logs of the worker |
| `MerlAIn.Api.Campaign`, `MerlAIn.Agent.Designer` | Planned | Reserved names, not emitted yet; they appear once something uses them |

The tree is a naming scheme, not a call hierarchy. The API, its search calls and its agent run in
one process and share the trace id of a request, so one trace in the dashboard spans several of
them. Application logs, including the tool-call logs of the agent, all belong to `MerlAIn.Api`: the
host's loggers have a single resource. The worker is another process, so its logs belong to
`MerlAIn.Worker.Import`, and its indexing calls are listed there too, not under
`MerlAIn.Api.Search`. Each log record carries the trace and span ids of the request or turn that
wrote it.

An import continues the trace of the upload that asked for it: the worker's `import book` span and
its indexing spans carry the trace id of the API's `POST /api/v1/books/`, so one trace shows both.
The dashboard lists the import next to the upload rather than under it, because the parent of the
import span is not exported.

Each service is its own OpenTelemetry resource, and its `service.instance.id` equals its name.
The SDK would otherwise generate a random instance id at every start, and the dashboard would list
each restart as another resource (`MerlAIn.Api-1a2b3c4d`). A dashboard that already received
telemetry under those random ids keeps listing them until it restarts:
`docker compose restart aspire-dashboard`. The API runs as one instance. The import worker can run
as several replicas: each sets `Import__WorkerInstance` (`2` for `import-worker-2`), which is
appended to the name, so the replicas have the instance ids `MerlAIn.Worker.Import` and
`MerlAIn.Worker.Import-2`, and a restarted replica keeps its own. Once a name has two instances,
the dashboard lists each as `<name>-<instance id>`, for instance
`MerlAIn.Worker.Import-MerlAIn.Worker.Import-2`. Give each replica its own value: two that leave it
empty are shown as one.

To add a service, declare its name in `src/MerlAIn.Api/Telemetry/TelemetryServices.cs`, create its
`ActivitySource` (and `Meter` if it measures) with that name, and list it in `TelemetryExport`. The
API service is the exception: its spans come from the ASP.NET Core instrumentation, not from a
source of its own.

The dashboard is for short-term diagnostics: its telemetry is lost on restart and it is not a
durable monitoring backend. To send telemetry elsewhere, set `OTEL_EXPORTER_OTLP_ENDPOINT` in
`.env` to the backend's address as seen **from the app and worker containers**, and optionally set
`OTEL_EXPORTER_OTLP_PROTOCOL` and `OTEL_EXPORTER_OTLP_HEADERS` for its protocol and credentials.
The default is OTLP/HTTP at `http://aspire-dashboard:18890`; the UI port can be changed with
`ASPIRE_DASHBOARD_PORT`. Changing `.env` requires recreating those containers (`docker compose up
-d`). For non-Compose runs, telemetry export is enabled only when `OTEL_EXPORTER_OTLP_ENDPOINT` is
set.

To see agent telemetry, configure a model and ask a question that invokes the agent. Without a
model, the fallback search does not create an agent run. If the dashboard has no telemetry, check
the app's OTLP endpoint and the dashboard logs; telemetry emitted before the dashboard was
available may be lost.

## Development and tests

With the Compose stack running, start the Vite development server in another terminal:

```sh
cd web
npm ci
npm run dev
```

The Vite server proxies `/api` to `http://127.0.0.1:5080`. Every API feature lives under `/api/v1`.

Run the API and web checks from the repository root:

```sh
dotnet build src/MerlAIn.Api/MerlAIn.Api.csproj --configuration Release
dotnet test tests/MerlAIn.Api.Tests/MerlAIn.Api.Tests.csproj --configuration Release
cd web
npm ci
npm test
npm run lint
npm run build
```

GitHub Actions runs these checks for pushes and pull requests. `podman compose` can be used instead
of `docker compose`.

The app image installs Tesseract. To run the API on the host instead, install Tesseract with the
`fra` and `eng` language data on `PATH`, or set `Import__TesseractPath`; without it, the OCR test
is skipped.

## Persistent data

Compose creates separate named volumes for:

| Volume | Contents |
| --- | --- |
| `postgres_data` | Accounts, sessions, and books (conversations are not stored) |
| `meilisearch_data` | Search index |
| `garage_metadata` | Garage metadata and object index |
| `garage_data` | Original PDF objects |
| `garage_snapshots` | Garage metadata snapshots |
| `valkey_data` | Import requests waiting in the broker |

`docker compose down` stops and removes the containers but keeps these volumes. `docker compose
down -v` permanently deletes the database, index, Garage metadata, snapshots, imported books and
the broker's requests.
No backup or restoration procedure is provided; the host operator owns backups. Garage is a
single-node setup without data redundancy. Keep its metadata on local storage; its metadata
database is LMDB, for which NFS is discouraged.

To use another S3-compatible service, set `MERLAIN_S3_ENDPOINT`, `MERLAIN_S3_REGION`,
`MERLAIN_S3_BUCKET`, `MERLAIN_S3_ACCESS_KEY`, and `MERLAIN_S3_SECRET_KEY` in `.env`. Garage remains
available in the default Compose stack but is not used by the app with that configuration.

## Project references

- [API reference](https://coffeesoftdotdev.github.io/MerlAIn/api-reference.html): every call,
  generated from the OpenAPI contract
- [Writing a client](docs/api/ecrire-un-client.md) (in French): API contract, sign-in and rules
- [Core PRD](docs/product/prd/merlain-core-prd.md) and
  [Grimoire PRD](docs/product/prd/merlain-grimoire-prd.md) (in French, drafts)
- [Handoff](docs/handoff.md)
- [Rulebook-chat-first decision](docs/decisions/rulebook-chat-first.md)
- [Tablet mock notes](docs/design/grimoire-tablet-mock.md)
- [Rulebook MVP requirements addendum](docs/product/prd/merlain-rulebook-mvp-requirements-addendum.md)
  (historical)
- [Architecture decisions](docs/planning/adrs/), each tagged with its module

The product PRDs and requirements addendum are drafts, not additional approved delivery scope.

## License

MerlAIn is released under the [MIT license](LICENSE). The Copilot instruction files in
`.github/instructions/` come from
[github/awesome-copilot](https://github.com/github/awesome-copilot) and keep their
[MIT notice](.github/instructions/LICENSE). Neither licence covers rulebooks or other game
content that you import.
