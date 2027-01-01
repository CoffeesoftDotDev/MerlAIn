# Dapr interactions and local service addressing

> **Module:** the first-campaign workflow of issue [#4](https://github.com/CoffeesoftDotDev/MerlAIn/issues/4),
> answered from the one service-to-service interaction that is built: the search service
> ([ADR 0011](../../planning/adrs/0011-service-de-recherche-invocation-dapr.md), accepted).

> **Status: built and measured for the search service; candidate for the campaign services.**
> Written on 2027-01-01 for this criterion of issue #4: "Define Dapr interactions and local service
> addressing, including which interactions are synchronous, which need events, and failure behavior.
> Do not invent event infrastructure where it is unnecessary." The owner decided the same day that
> Dapr is part of Jalon 1 and no longer deferred. Sections 2 to 5 describe what is built. Section 6
> maps the campaign workflow onto it as a **candidate** and section 7 lists what stays open. This page
> does not complete issue #4: the review by the prospective identity, campaign and UI owners is still
> required, and the campaign services do not exist.

Labels are those of the [discovery document](discovery.md): **Evidence** (built or measured),
**Candidate** and **Open**. Every measured figure was taken by the author on 2027-01-01 with daprd
1.19.3 on Podman 6.2, with Docker Compose v5.8.1 as the Compose provider. Docker itself was not
tested. The decisions and the full measurements are in ADR 0011; this page keeps what issue #4 asks
for.

## 1. Short answer

| Question of issue #4 | Answer |
| --- | --- |
| Which interactions are synchronous? | Every call whose caller needs the outcome to continue. Today that is the search, queries and index writes, through Dapr service invocation. The campaign workflow would follow the same rule (section 6). |
| Which need events? | One: the import request (topic `book.import.requested`, pub/sub on Valkey), because an import runs for minutes and the API answers the upload at once. No other interaction has an asynchronous consumer, so no other event exists. |
| How are services addressed locally? | A caller talks to the sidecar of its own container and names the app id of the callee. Sidecars find each other with Dapr's default name resolution on the Compose network. No Dapr port is published on the host. |
| What happens when a callee fails? | The caller gets one known error ("La recherche ne répond pas.") in 0.05 s to 16 s in the measured cases, never the 30 s budget. A book imported during an outage ends `Ready` with a search-index error and a reindex repairs it (section 5). |

## 2. App ids and Compose services

**Evidence.** Three processes take part. Each has a Dapr app id (what a caller names), a Compose
service with its sidecar (where it runs) and a telemetry resource (what the dashboard shows,
[ADR 0009](../../planning/adrs/0009-noms-stables-des-services-observabilite.md)).

| Dapr app id | Compose service (sidecar) | Telemetry resource | Role |
| --- | --- | --- | --- |
| `merlain-api` | `app` (`app-dapr`) | `MerlAIn.Api` | The public API. Publishes the import requests and calls the search service. |
| `merlain-import-worker` | `import-worker` (`import-worker-dapr`); with the `workers` profile also `import-worker-2` (`import-worker-2-dapr`) | `MerlAIn.Worker.Import` | Takes the import requests one at a time and calls the search service to index them. The replicas share one app id and compete for the requests. |
| `merlain-search` | `search` (`search-dapr`) | `MerlAIn.Api.Search` | Owns the search engine: the only process that talks to Meilisearch when the search goes through Dapr. It holds no database, storage or broker secret. |

The pattern is one app id per role, `merlain-` followed by the role. The Compose service is named
after the role (`app` for the API) and its sidecar is `<service>-dapr`. A new service follows it and
adds a row here and in the mapping table of ADR 0009.

## 3. Synchronous by default, an event only for an identified asynchronous consumer

**Evidence.** The rule, from ADR 0003, ADR 0010 and ADR 0011:

1. A call whose caller needs the outcome to continue is a synchronous service invocation.
2. An event exists only when a consumer works asynchronously and the producer does not wait for it.
   Today that is the import worker.
3. Dapr is used for three things: pub/sub (the `pubsub` component, the Redis protocol served by
   Valkey), service invocation, and the environment-variable secret store that hands the broker
   password to the sidecars that carry the import requests. No actors, state store or bindings.
4. Dapr is a transport, not an authorization authority (discovery, section 3.2). The search service
   receives no user context, and nothing authenticates one service to another (ADR 0011, decision 9).

| Interaction | Kind | From, to | Why this kind |
| --- | --- | --- | --- |
| Import request | Event, topic `book.import.requested` | `merlain-api` to `merlain-import-worker` | An import runs for minutes; the API answers the upload at once and a worker takes the request later ([ADR 0010](../../planning/adrs/0010-worker-import-pub-sub-dapr.md)). |
| Search, keyword, semantic or hybrid | Invocation, `POST /internal/search/v1/queries` | `merlain-api` (answers, agent tool, search endpoint) and the replay command, to `merlain-search` | The result is the next step of the caller. |
| Write passages | Invocation, `POST /internal/search/v1/sections` and `PUT /internal/search/v1/books/{bookId}/sections` | `merlain-import-worker` (import) and `merlain-api` (reindex), to `merlain-search` | The caller must know whether the write happened. |

## 4. Local service addressing

**Evidence.**

1. A caller talks to the sidecar of its own container, with an ordinary `HttpClient`:
   `POST {Dapr__HttpEndpoint}/v1.0/invoke/{Search__ServiceAppId}/method/internal/search/v1/queries`,
   with the `traceparent` header. In Compose, `Dapr__HttpEndpoint` is `http://app-dapr:3500`,
   `http://import-worker-dapr:3500` or `http://import-worker-2-dapr:3500`, and `Search__ServiceAppId`
   is `merlain-search` by default.
2. The sidecars find each other with Dapr's default name resolution, mDNS. Nothing is configured on a
   Compose network, and every start of the whole stack found the service (a restart of the search
   sidecar alone is the exception, section 5).
3. The sidecar of the callee reaches its application at `search:8080` (`--app-port 8080
   --app-channel-address search`): the application is another container, not `localhost`.
4. Every sidecar on the way takes `--max-body-size 64Mi`: Dapr refuses bodies over 4 Mi by default,
   and the passages of a book can be larger. Measured with this setting: 42,587,215 bytes accepted,
   74,527,645 bytes refused with 413.
5. Nothing waits for anything. The callers have no `depends_on` on the search service: a call that
   comes too early is answered "unavailable", it does not crash them. After a start, the first
   successful call came 4.7 s (service restart) and 6.4 s (sidecar restart) later.
6. No Dapr port is published on the host. The application's port is the only one, and the dashboard's
   when the `dashboard` profile is on.

**Candidate fallback.** If a host filters multicast and the sidecars do not find each other, Dapr's
alpha `nameformat` resolver is the way out (a format such as `{appid}-dapr:50002`). It was measured
in a preliminary test only and is not wired in Compose, because nobody needs it today.

## 5. Failure behavior

**Evidence.** A caller turns every failure into the `SearchUnavailableException` the in-process
search already throws, so the code of the callers does not change (the search endpoint still answers
503). Each call has its own budget: 30 s for a query (`Search__QueryTimeoutSeconds`), 1200 s for a
write (`Search__IndexTimeoutSeconds`). There is no retry in the client; every operation of the
service is idempotent, so a replay by Dapr or a later retry is safe.

| What fails | What the caller gets | Measured |
| --- | --- | --- |
| The search service is stopped | 503, "La recherche ne répond pas." | 2.3 to 2.6 s per call; 4.7 s from the start command to the first success |
| The sidecar of the service is stopped or killed | The same message | About 10 ms stopped, 0.05 to 0.11 s killed |
| The sidecar of the service is frozen (`podman pause`) | The same message | 11.7 s and 16.0 s, under the 30 s budget |
| The engine behind the service is down | 503 with the reason as `detail`, the same as in process | 2.86 s through Dapr, 2.82 s in process |
| A call exceeds its budget | "La recherche ne répond pas à temps." | Covered by a test with short budgets. No measured failure reached the 30 s query budget, and the 1200 s write budget was not run |
| The answer is unreadable, or another status | "La recherche a renvoyé une réponse illisible.", or "La recherche a refusé la requête (status)." | Covered by tests, not observed on the stack |

Two consequences of those failures are worth knowing before building on them:

- **A restart of the search sidecar alone** makes about half of the calls from the other sidecars fail
  fast for exactly 60 s, then none (9 failures of 18 calls in each 10 s window). The sidecar log shows
  the cause: the address of the container changes at each start on Podman while the callers keep the
  previous address for 60 s next to the new one. Restarting `app-dapr` and `import-worker-dapr` right
  after clears it (0 failures in 75 s). Not verified on Docker, which may give a restarted container
  the same address.
- **An import during an outage** is not lost. The per-page indexing errors are swallowed, and the book
  ends `Ready` with a search-index error: 10.3 s for three pages with the service stopped, under 0.1 s
  with its sidecar stopped. `POST /api/v1/books/{id}/reindex` repairs it. A retry on a transport
  failure or a fail-fast window in the client are follow-ups of ADR 0011, not decisions.

The [troubleshooting page](../../troubleshooting.md) has the symptoms and the commands.

## 6. Candidate interactions of the campaign workflow

**Candidate, not agreed.** The discovery document (section 5) proposes three deployables, the web
application with its backend-for-frontend, identity and campaigns, and synchronous invocation for the
requests that the backend-for-frontend routes to identity or campaigns, because each of them needs an
immediate outcome. Applied to the first workflow (discovery, section 2):

| Interaction | Kind | From, to | If the callee is unavailable |
| --- | --- | --- | --- |
| Sign in, read the session, sign out | Invocation | Backend-for-frontend to identity | An explicit failure and no fallback session (discovery, section 4.1). |
| Create a campaign | Invocation | Backend-for-frontend to campaigns, and to identity if membership administration stays there (issues [#6](https://github.com/CoffeesoftDotDev/MerlAIn/issues/6) and [#7](https://github.com/CoffeesoftDotDev/MerlAIn/issues/7)) | No success reported before both steps completed (discovery, section 3.1). |
| Promote, invite, revoke | Invocation | Backend-for-frontend to campaigns | Fail closed: the change does not happen and the caller is told. |
| Private idea, draft scene, publish, read a published scene | Invocation | Backend-for-frontend to campaigns | An explicit save failure, never a success without persistence (discovery, section 4.3). |
| Current membership of a user in a campaign | Invocation, on every request | Campaigns to identity, if identity owns memberships | Deny: revocation must stop later requests (discovery, section 3.2). |
| Anything that would need an event | None identified | | No pub/sub, broker, actors or domain events "without an evidenced asynchronous consumer" (discovery, section 5). |

What the search service gives to those services, so that a new one starts from it:

- The caller's interface does not change. The transport is a setting with an in-process default, so
  a service runs without Dapr in tests and in the local profile without Dapr.
- One contract class per service, generated by the code, published under `contracts/internal/`
  and guarded by a snapshot test; the same contract suite runs through both transports.
  `contracts/README.md` has the rules and the steps to add a service.
- A service that cannot serve answers 503 `application/problem+json` with the reason, the caller maps
  every failure to one exception and one message, and every call has its own budget.
- Every operation is idempotent, because Dapr can replay a transport failure.

What it does not give: the search service has no user context. For the campaign services the
authenticated principal and the authorization context must be conveyed and checked explicitly on each
call (discovery, section 3.2), and how is open.

## 7. What stays open in issue #4

- **Open:** the service set, and who owns membership (identity or campaigns). The conflict with issues
  #6 and #7 (discovery, section 3.1) decides whether the call from campaigns to identity exists.
- **Open:** how the authenticated principal and the authorization context travel between services,
  and whether services authenticate each other. Nothing does today (ADR 0011, decision 9).
- **Open:** the behavior of a campaign creation that spans two services, if membership stays with
  identity: the contract must define failure and recovery without reporting a success that did not
  complete.
- **Open:** the app ids, the exact endpoints and the `manual-core` Compose profile of identity and
  campaigns. The technical owner confirms them (discovery, section 5). Issues #6 to #9 stay deferred,
  so none of it is built.
- **Open:** a retry or a fail-fast window in the clients, and how to restart a sidecar without the
  60 s episode of section 5. They apply to every service, so they are decided once, with the first
  campaign service or before.
- **Open:** whether multicast name resolution holds on every host the project supports. Only the
  `nameformat` fallback was measured.
- **Open:** the review of the contracts and of this page by the prospective identity, campaign and UI
  owners, which is the Definition of Done of issue #4. The two OpenAPI drafts in this folder are
  unchanged by this page, and they do not describe Dapr addressing.
