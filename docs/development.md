---
title: Development
description: Toolchain, running and testing MerlAIn, conventions, and building and publishing this site.
---

# Development

## Toolchain

- .NET 10 SDK
- Node.js 24 and npm
- Docker or Podman with Compose, for the backing services
- Optional: Tesseract with `fra` and `eng` data to run OCR on the host
- Optional: [uv](https://docs.astral.sh/uv/) or Python 3.13 to build this site

## Run while you code

Start the stack, then the Vite development server:

```sh
docker compose up --build -d
cd web
npm ci
npm run dev
```

Vite proxies `/api` and `/health` to `http://127.0.0.1:5080`, so the interface reloads as you edit.
To change the API, rebuild it with `docker compose up --build -d app import-worker search`: the app,
the import worker and the search service share one image, so rebuilding only `app` leaves the
worker and the search service on the old code.

The stack runs the import and the search through Dapr: besides the app, PostgreSQL, Meilisearch and
Garage, it starts a Valkey broker, an import worker and a search service, each of the last two with
a Dapr sidecar. To work without any of them, set `IMPORT_QUEUE=InProcess` in `.env` and start only
the app: four containers, see [Running without Dapr](configuration.md#running-without-dapr).

To run the API directly on the host, give it reachable PostgreSQL, Meilisearch and S3 services (the
Compose file publishes none of them, so use an override or your own), then set
`ConnectionStrings__MerlAIn`, `Search__Url`, `Search__ApiKey`, `Storage__Endpoint`,
`Storage__AccessKey` and `Storage__SecretKey`. Set `ASPNETCORE_URLS=http://127.0.0.1:5080` to
match the Vite proxy, and `Auth__AllowHttpLocalhost=true` to sign in over HTTP. Free port 5080 with
`docker compose stop app`, then run:

```sh
dotnet run --project src/MerlAIn.Api --no-launch-profile
```

`--no-launch-profile` matters: the launch profile would replace your URL with port 5253. On an
empty database, create the account first by adding `-- --admin-setup --username mj`.

On the host, the API imports the books and searches inside its own process (`Import__Queue` and
`Search__Transport` are `InProcess` by default), so it needs no broker, Dapr sidecar, worker or
search service. A worker on the host (`--import-worker`, with `Import__Queue=Dapr`) needs a broker
and a sidecar of its own, reached through `Dapr__GrpcEndpoint`. A process that searches through Dapr
(`Search__Transport=Dapr`) needs a sidecar too, reached through `Dapr__HttpEndpoint`, and the search
service (`--search-service`, which stays `InProcess` and takes the Meilisearch settings) behind
another sidecar. The Compose stack provides all of them, see
[Import worker](configuration.md#import-worker) and
[Search service](configuration.md#search-service).

For interface work only, `npm run dev:demo` serves fake data without any backend.

## Tests and checks

```sh
dotnet build src/MerlAIn.Api/MerlAIn.Api.csproj --configuration Release
dotnet test tests/MerlAIn.Api.Tests/MerlAIn.Api.Tests.csproj --configuration Release
cd web
npm ci
npm test
npm run lint
npm run build
```

API tests use a temporary SQLite database and in-memory fakes, so they need no services. The OCR
test is skipped without Tesseract, and the S3 contract tests and the Dapr sidecar test run only when
their environment variables are set. GitHub Actions runs these checks on pushes and pull requests.

The search port has one contract suite, `SectionSearchContractTests`, that runs twice against the
same backing port: in-process, and through the Dapr client, a simulated sidecar and the routes of
the search service. It needs no sidecar, and it is what keeps the two transports giving the same
results ([ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md)). The contract of
the search service has a snapshot test like the public one.

The Dapr sidecar test (`ImportDaprSidecarTests`) publishes an import request through a real
sidecar and broker and checks that the subscription receives it once, with its body and trace. It
runs when `MERLAIN_DAPR_TEST_GRPC_ENDPOINT` is the gRPC address of a sidecar that loads a pub/sub
component named `pubsub` (`MERLAIN_DAPR_TEST_PUBSUB` names another). The components of the Compose
stack do, with a broker reachable as `valkey` and its password in the sidecar's environment. From
the repository root, with a throwaway password:

```sh
docker network create dapr-test
docker run -d --name dapr-test-valkey --network dapr-test --network-alias valkey \
  valkey/valkey:8.1.13-alpine valkey-server --requirepass change-me
docker run -d --name dapr-test-sidecar --network dapr-test -p 127.0.0.1:15050:50001 \
  -e VALKEY_PASSWORD=change-me -v "$PWD/infra/dapr/components:/components:ro" \
  daprio/daprd:1.19.3 ./daprd --app-id merlain-adapter-test --dapr-grpc-port 50001 \
  --dapr-http-port 3500 --resources-path /components
MERLAIN_DAPR_TEST_GRPC_ENDPOINT=http://127.0.0.1:15050 dotnet test \
  tests/MerlAIn.Api.Tests/MerlAIn.Api.Tests.csproj --configuration Release \
  --filter FullyQualifiedName~ImportDaprSidecarTests
docker rm -f dapr-test-sidecar dapr-test-valkey && docker network rm dapr-test
```

In PowerShell, set `$env:MERLAIN_DAPR_TEST_GRPC_ENDPOINT = 'http://127.0.0.1:15050'` before
`dotnet test` and write each continued command on one line. A sidecar is the only way to see how
the trace context reaches the subscription: the sidecar-free test next to it covers only the
reading of that context.

## Conventions

- A feature is an operation under `/api/v1`; a host command needs an exception in
  [ADR 0005](planning/adrs/0005-api-first.md), such as the import worker and the search service,
  roles of the application process rather than features
  ([ADR 0010](planning/adrs/0010-worker-import-pub-sub-dapr.md),
  [ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md)). A breaking change goes
  to `/api/v2`.
- Say whether a change belongs to MerlAIn Core or to a module such as MerlAIn Grimoire, and update
  that module's pages and records. Today this is a product boundary: there is no module system in
  the code.
- The API contract is versioned in `contracts/openapi/merlain-api-v1.json`, and the contract
  between the app and the search service in `contracts/internal/merlain-search-v1.json`. A test
  fails when either drifts from the code. After an intended change, regenerate them (one command
  writes both) and review the diff:

  ```sh
  MERLAIN_UPDATE_OPENAPI=1 dotnet test tests/MerlAIn.Api.Tests/MerlAIn.Api.Tests.csproj
  ```

  In PowerShell, set `$env:MERLAIN_UPDATE_OPENAPI = '1'` first.

  The documentation site publishes the public contract and renders it as an API reference, linked
  from [HTTP API](api.md). Give each new route a resource tag from `ApiTags` (grouped by module in
  `OpenApiMetadata.cs`), a name and a summary. The internal contract is for the services only: the
  site copies it without rendering it. The rules of the folder, and the steps to add a service, are
  in [`contracts/README.md`](../contracts/README.md).

- `web/tests/contract.test.ts` checks that the interface only calls routes of the contract.
- Schema changes need an EF Core migration (`dotnet tool restore`, then
  `dotnet ef migrations add <Name> --project src/MerlAIn.Api`).
- Record lasting architecture choices as an ADR tagged `module-core` or `module-grimoire`, with a
  **Module** line under its title, and list it in the [Core](core/records.md) or
  [Grimoire](grimoire/records.md) records.
- Never commit secrets, rulebook content or personal data.
- Write the documentation in English and French, diagrams included: see
  [Languages](#languages).

## Measure retrieval

The replay command runs a list of questions against the imported books and compares semantic
ratios. With the same settings as a host run:

```sh
dotnet run --project src/MerlAIn.Api --no-launch-profile -- --replay /path/to/questions.json --ratios 0.5,0.8
```

Give an absolute path: `dotnet run` works from the project folder. The file is a JSON array; an
empty `expectedPages` means nothing relevant should be found, and `bookId` is optional:

```json
[
  { "question": "How does initiative work?", "expectedPages": [12, 13] }
]
```

The command searches like the API does. The host run above searches in-process
(`Search__Transport` is `InProcess` by default), so it needs the Meilisearch settings of a host run
and no sidecar. In the Compose stack the default is `Dapr`: the command then goes through the
sidecar of its container to the search service, so the stack must be running.

```sh
docker compose run --rm -v /path/to/questions.json:/questions.json:ro app --replay /questions.json
```

With `IMPORT_QUEUE=InProcess` or `SEARCH_TRANSPORT=InProcess` in `.env`, the command calls
Meilisearch itself and needs only the services the app depends on.

## Build this documentation

The site uses Sphinx, Furo and MyST Markdown. It is always published in English, at the site root,
and in French, under `/fr/`. The English sources are in `docs/`; the French tree,
`docs/_i18n/fr/`, has the same paths and file names.

```sh
uv run --with-requirements docs/requirements.txt sphinx-build -W --keep-going -b html docs docs/_build/html
uv run --with-requirements docs/requirements.txt sphinx-build -W --keep-going -c docs -D language=fr -D html_theme_options.source_directory=docs/_i18n/fr/ -b html docs/_i18n/fr docs/_build/html/fr
```

Without uv:

```sh
pip install -r docs/requirements.txt
sphinx-build -W --keep-going -b html docs docs/_build/html
sphinx-build -W --keep-going -c docs -D language=fr -D html_theme_options.source_directory=docs/_i18n/fr/ -b html docs/_i18n/fr docs/_build/html/fr
```

`-W` turns warnings into errors, as in the publishing workflow. Links that leave `docs/` are
rewritten to GitHub at build time, so write them as normal relative links; a French page uses the
same links as its English counterpart.

Brand images live in `docs/assets/logo/`; the files the site and the app actually serve are copies
in `docs/_static/` and `web/public/`.

### Languages

- Every change to a guide or module page goes to both languages in the same edit: `docs/<path>.md`
  and `docs/_i18n/fr/<path>.md`. The French page keeps the same path, toctree entries and heading
  structure. It translates prose, headings, captions, alt text and comments in examples, and keeps
  code, commands, option names, paths and the labels of the (French) interface.
- Diagrams follow the same rule: each `docs/assets/*-workflow.svg` has a French version with the
  same name in `docs/_i18n/fr/assets/`, and Mermaid labels are translated.
- Project records (ADRs, PRDs, design notes, decisions, history and the handoff) are not
  translated: each one is copied unchanged into `docs/_i18n/fr/`, and a change to a record is made
  in both copies.
- The switch links rely on identical paths. The publishing workflow fails when a page exists in
  one language only, or when a record differs between the two trees.

## Documentation workflows

| Workflow | Runs on | Does |
|---|---|---|
| [`pages.yml`](../.github/workflows/pages.yml) | Changes to `docs/`, `contracts/` or the workflow itself | Builds both languages with `-W`; from `main`, publishes to [GitHub Pages](https://coffeesoftdotdev.github.io/MerlAIn/) |
| [`docs-review.md`](../.github/workflows/docs-review.md) | Pull requests changing documentation | An [agentic workflow](https://github.github.com/gh-aw/) reviews it and comments once |

Publishing requires **Settings → Pages → Source: GitHub Actions**, set once per repository.

The review follows the `dev-docs-site` skill, which the workflow checks out from the
`CoffeesoftDotDev/Plugin-Marketplace` repository. That repository must be public: no token is used
to read it. The review does not run for pull requests from forks.

The review authenticates to Copilot with the `copilot-requests` permission, which needs
organisation Copilot billing. Without it, remove that permission from `docs-review.md` and set the
`COPILOT_GITHUB_TOKEN` secret. After editing `docs-review.md`, recompile it with
`gh aw compile docs-review` and commit the generated `.lock.yml`.
