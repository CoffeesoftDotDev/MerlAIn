---
title: Handoff
description: Start here to resume MerlAIn on another machine with only the cloned repository.
---

# Resume MerlAIn from here

**Snapshot: 2027-01-01**, `main` at `cac7727` before this update. This page is the entry point for
resuming the work with only a clone of the repository. The conversations, local workflow records
and attachments stayed on the previous machine; what is needed to continue is carried here and in
the linked documents.

## Where things stand

- **Modules:** MerlAIn is modular. Everything built so far is the **MerlAIn Grimoire** module
  (books, import, search, chat) on top of the mandatory **MerlAIn Core** module (sign-in, API,
  storage, deployment, observability). The owner confirmed this boundary on 2026-12-31. The code
  is not split by module. Requirements: [Core PRD](product/prd/merlain-core-prd.md) and
  [Grimoire PRD](product/prd/merlain-grimoire-prd.md), both drafts.
- **Application code:** the Jalon 1 rulebook chat is in `src/` and `web/`, merged into `main`
  ([#32](https://github.com/CoffeesoftDotDev/MerlAIn/pull/32),
  [#33](https://github.com/CoffeesoftDotDev/MerlAIn/pull/33), then
  [#36](https://github.com/CoffeesoftDotDev/MerlAIn/pull/36) to
  [#40](https://github.com/CoffeesoftDotDev/MerlAIn/pull/40)):
  - Sign-in with one local account; PDF import with S3 storage, background processing, OCR of
    scanned pages and partial-failure reporting.
  - Passages split at heading levels 1 to 3, indexed in Meilisearch with local multilingual
    embeddings, with a manual reindex.
  - A « Journal des imports » page next to **+** in the library lists each book's import events
    (OCRed pages, failures with their reason, retries), also served by
    `GET /api/v1/books/{id}/logs`.
  - Chat through Microsoft Agent Framework and an MCP `search_rules` tool over the imported
    books. The agent splits a question into up to four queries, and the answer lists them.
    Without a model, the retrieved passages are shown.
  - OpenTelemetry traces, metrics and logs for the agent, model calls and tool (each tool call
    is logged; message and argument content is opt-in); Compose includes an optional, loopback-only
    Aspire Dashboard (`dashboard` profile) for short-term diagnostics
    ([setup and limitations](../README.md#agent-diagnostics)).
  - The Grimoire design with a splash screen. `npm run dev:demo` in `web/` adds an opt-in preview
    of a campaign with invented data; it is not a feature.
  - Fixes of 2026-12-31 ([#40](https://github.com/CoffeesoftDotDev/MerlAIn/pull/40)): the index is
    reconciled with the saved pages after each import, forced OCR reads every page again, a failed
    reindex keeps the previous passages, and sign-in over HTTP is accepted only from the same
    machine.
  - Conversations live only for the sign-in session. On 2027-01-01 the owner asked to keep them 30
    days instead, stored encrypted per user on the basis of the account's database GUID: not built
    yet (FR-GRM-017, [ADR 0012](planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md),
    accepted).
  - Every capability is an operation under `/api/v1`
    ([HTTP API](api.md), [writing a client](api/ecrire-un-client.md)).
  - The book import runs in its own worker container (issue #28, merged in
    [#44](https://github.com/CoffeesoftDotDev/MerlAIn/pull/44)): the API
    publishes the book id through Dapr pub/sub on a Valkey broker, and an import worker of the same
    image (`--import-worker`) imports it. Several workers can run; a lease in the database lets
    one of them take each book, and a sweeper hands back lost requests. `IMPORT_QUEUE=InProcess`
    imports inside the API instead, with no Dapr
    ([ADR 0010](planning/adrs/0010-worker-import-pub-sub-dapr.md), accepted on 2027-01-01;
    [configuration](configuration.md#import-worker)).
  - The search engine is called from its own container too (issue #28). The
    search service is the same image started with `--search-service`, and the API and the import
    workers reach it through Dapr service invocation, each through its own sidecar, under the app id
    `merlain-search`. It is the only process that talks to Meilisearch. `IMPORT_QUEUE=InProcess`
    (or `SEARCH_TRANSPORT=InProcess`) makes each process call Meilisearch itself, as before. The
    public API contract is unchanged; the contract between the services is
    `contracts/internal/merlain-search-v1.json` ([rules](../contracts/README.md))
    ([ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md), accepted;
    [Dapr interactions](architecture/first-campaign/dapr-interactions.md);
    [configuration](configuration.md#search-service)).
- **Documentation site:** <https://coffeesoftdotdev.github.io/MerlAIn/>, published from `docs/`
  and the API contract by [`pages.yml`](../.github/workflows/pages.yml), in English and in French
  (under `/fr/`, from `docs/_i18n/fr/`). The
  [docs review workflow](../.github/workflows/docs-review.md) runs on pull requests and checks out
  the `dev-docs-site` skill from the `Plugin-Marketplace` repository, which must be public (no
  token is used).
- **Verified on 2026-12-31:** on the development host, `dotnet test` passed 125 tests and skipped 4
  (the Garage and VersityGW storage contract tests and the Dapr sidecar test, which need a real
  service, and the Tesseract test, not configured in the test run); the web tests passed (28). The
  PDF text tests, including the Tesseract one, passed earlier in a Linux container. The import
  worker ran against a real stack on Podman (daprd 1.19.3, Valkey 8.1.13, PostgreSQL 17,
  Tesseract), and the Dapr sidecar test passed against a real sidecar and broker: see the
  [results](planning/adrs/0010-worker-import-pub-sub-dapr.md#confirmation) in ADR 0010 and the
  [test recipe](development.md). CI, the site build and CodeQL passed on
  `80e7e5c`. CI can fail intermittently on the telemetry export test, as on `9482874`: two
  concurrent stops of the test host race in `TelemetryExport.StopAsync` (reproduced locally, not
  fixed). A host-run API needs `Import__TesseractPath` (or Tesseract on `PATH`), otherwise every
  page that needs OCR fails.
- **Verified on 2027-01-01 (search service):** on the development host, `dotnet test` passed 201
  tests and skipped 4, and the search contract suite runs through both transports (in process, and
  the Dapr client against a simulated sidecar and the service routes). The Release build has no
  warning, the public OpenAPI contract is unchanged and the internal one is committed. On the same
  Podman stack (daprd 1.19.3, Docker Compose v5.8.1 provider) the stack was healthy in 45 s, an
  import went through the worker and the search service, 16 of 16 answers were identical through
  Dapr and in process, and stopping, killing or freezing the service or its sidecar gave the
  failures measured in
  [Dapr interactions](architecture/first-campaign/dapr-interactions.md#5-failure-behavior).
- **Not verified:** a real tablet, the layout at 320, 390, 768 and 1180 px, a deployment on the
  local network, HTTP sign-in to the app container behind Compose networking, a real scanned
  book, and the comparison of retrieval options on real French and English questions. For the
  import worker: the application image built from the `Dockerfile` (the Podman machine that ran
  the checks could not reach npm or NuGet, so the image was assembled from a publish made on the
  host), Docker itself (the checks ran on Podman), a real Redis (Valkey only), and the default
  lease, requeue and sweep durations (120, 300 and 30 seconds; the checks used 15, 20 and 5) on a
  large book. For the search service: a restart of the search sidecar alone on Docker (on Podman
  it makes about half of the calls fail for 60 s), a network that filters multicast (the sidecars
  find each other by mDNS), and the 1200-second indexing budget, never reached (calls of 330 and
  1100 seconds passed in a preliminary test).
- The [design mock](design/grimoire-tablet-mock.md) (version P20) with invented content remains
  the reference for the cockpit.
- **Requirements and architecture:** the first milestone is single-user and is tested from the
  tablet over the local network
  ([requirements addendum](product/prd/merlain-rulebook-mvp-requirements-addendum.md), now
  historical: the module PRDs above carry it forward). Twelve architecture decision records
  (ADRs) were accepted on 2026-12-30, 2026-12-31 and 2027-01-01, each naming its module; on
  2027-01-01 [ADR 0012](planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md)
  (conversations kept 30 days, encrypted; not built yet) superseded ADR 0006.
- **Direction:** a chat over the rulebook first, the cockpit (Campaign Studio, Live GM Console)
  after. See the [decision record](decisions/rulebook-chat-first.md).
- **UX plan:** [proposed](design/ux/ux-studio-console-plan.md), waiting for choices C1 to C14
  (C3 to C6 and C11 are answered).
  Nothing from it is implemented.
- **Mock review:** the second review of P20 found one medium and four low findings (below).
- **Work tracking:** the first milestone is tracked in the GitHub
  [Jalon 1 milestone](https://github.com/CoffeesoftDotDev/MerlAIn/milestone/1) (#5, #21 to #26,
  #41, and #28 and #4 since 2027-01-01; #21 and #23 are closed). On 2027-01-01 the owner decided
  that Dapr is no longer deferred and belongs to Jalon 1, so
  [#28](https://github.com/CoffeesoftDotDev/MerlAIn/issues/28) (Dapr foundations) and
  [#4](https://github.com/CoffeesoftDotDev/MerlAIn/issues/4) (service contracts for the first
  campaign workflow) moved into the milestone and lost the `deferred` label. Each issue carries its
  current state and evidence. Issues #3 and #6 to #11 stay open outside it. #3 and #6 to #9 are
  campaign work: review them against the current decisions before starting. The
  [readiness guide](history/implementation-readiness.md) that ordered them is archived. All of
  #3 and #6 to #11 carry the `deferred` label, as does
  [#29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29) (backup methodology, much later).
  Of #28, the pub/sub import worker and the search service (synchronous invocation, with the
  contract between the services under `contracts/`) are built (above). Of #4, only the Dapr
  interactions are answered, in [Dapr interactions](architecture/first-campaign/dapr-interactions.md);
  its service set, campaign contracts and ownership matrix stay open and wait for #3.
- **Branches:** `feat/scaffolding` (PR #13, DevUI-first rulebook PRD) is not merged into `main`.
  Its PRD was restored under `docs/product/prd/`; DevUI is no longer required.

## How to read this page

| Label | Meaning |
| --- | --- |
| **Decided** | The GM (@Justrebl) said or confirmed it. |
| **Proposed** | Recommended by a working session. The GM has not confirmed it. |
| **Simulated** | Exists only as a fake in the mock. |
| **Open** | Not decided, unverified, or contradicted by another record. |

## Set up on another machine

1. Clone the repository and open it: `git clone https://github.com/CoffeesoftDotDev/MerlAIn`.
2. **HVE Core:** `.github/copilot/settings.json` offers the
   `hve-core` plugin. In Copilot, confirm that the plugin is installed and that `/rpi` is
   available. If it is not, apply [the repository instructions](../.github/copilot-instructions.md)
   by hand.
3. Run the application with Docker Compose (or Podman Compose): follow
   [Run locally](../README.md#run-locally), which also covers the optional remote model. Each
   user imports their own book.
4. Optionally open `prototypes/grimoire-mock/grimoire-maquette.html` in a browser and run its
   checks (Node.js 22 or later and Microsoft Edge); see
   [Checking it again](design/grimoire-tablet-mock.md#checking-it-again). On 2026-12-29 they
   ended with `PASS: 89 checks`.

The owner's own instance takes its service dependencies from the `Justrebl/homelab` repository
(private; you need access to it). An Azure OpenAI deployment was configured through `.env` on the
development machine on 2026-12-30. Keep credentials out of the repository (`.env` is ignored).

## Decided

| Decision | Detail |
| --- | --- |
| Order of work | Rulebook chat first, cockpit after. The GM is the first user; players come later. |
| Two modes | **Préparation** (Raconter, graph, entity card; no chat) and **Assistance in-game** (chat, graph, rule page or card; no Raconter). One campaign graph. |
| One input field | No « Chercher » / « Demander ». The Grimoire guesses the answer form and asks only when it really hesitates. |
| Answer order | For an answer with a form (number with conditions, cases, steps, yes or no): « Interprétation du Grimoire · [forme] » comes first, then « Le livre dit : » and the quote, then « Interprétation : » and the reference. Answers without a form are unchanged (quote, then interpretation). |
| Goblin exception | « gobelin » shows the creature card with fixed fields and the associated page; card and page stand for the quote. The GM wants all the card's information visible. |
| Entity cards | Monsters, characters, places and the like are all wanted (2026-12-31). The first milestone keeps the creature card only (E12). |
| Source page | A cited page opens beside the conversation without a tap and **replaces an open entity card** (confirmed in the mock as it is). |
| Conversations | The GM's conversations are kept 30 days, stored encrypted per user on the basis of the account's database GUID (2027-01-01; not built yet). This replaces the 2026-12-30 rule, still what the code does: they live in the server's memory for the sign-in session only. |
| Device and book | Tablet first. The first book is a PDF with selectable text; the GM named « The One Ring (Hobbit) ». French and English books. |
| Model and rights | A remote model may receive book excerpts. Homebrew use of the GM's own copy, including card extraction and page display: the GM's declaration, not legal advice. |
| Raconter | Preparation and recap, not play. Above a confidence threshold link automatically, otherwise ask. Flag an undescribed branch, invent nothing. Resolve descriptions, not only names. |
| Graph and trail | Colour and icon per entity type, navigation trail, Chat and Graph as independent starting points. |
| Mock test timer | Removed. |
| Services | The owner's own instance takes its dependencies from `Justrebl/homelab`. |
| First milestone | Single user. Includes a deployed instance on the local network, tested from the tablet. Docker Compose is used from development on, then by anyone who wants simpler deployment. The owner's own host (an LXC) is personal setup, not a project requirement. |
| Object storage | S3-compatible. Garage is provided by default; an existing S3 service can be used instead ([ADR 0001](planning/adrs/0001-stockage-objet-s3.md)). |
| Access, first milestone | One local account. HTTPS comes from the operator's own reverse proxy; the project ships none ([ADR 0002](planning/adrs/0002-protection-acces-comptes-locaux.md)). |
| Service communication | Dapr is the target ([ADR 0003](planning/adrs/0003-communications-internes-dapr.md)). On 2026-12-31 the owner asked to start with the import worker, fed by Dapr pub/sub: built, and accepted by the owner on 2027-01-01 in its [ADR 0010](planning/adrs/0010-worker-import-pub-sub-dapr.md), which amends ADR 0003. On 2027-01-01 the owner decided that Dapr is no longer deferred and belongs to Jalon 1; synchronous invocation is now used once, by the search service of [ADR 0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md) (accepted on 2027-01-01). Which other interactions exist is recorded as candidates in [Dapr interactions](architecture/first-campaign/dapr-interactions.md). |
| Language and interface | .NET for the agent and backend; React and Vite for the web interface. |
| Models | Embeddings run locally by default; the remote LLM is configurable. |
| Agent diagnostics | Aspire Dashboard locally for short-term traces, metrics and logs; OTLP can target another backend through environment variables. Conversation content is only captured when `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true`. Traces and metrics come from named services (`MerlAIn.Api`, `MerlAIn.Api.Search`, `MerlAIn.Agent.Chat`, `MerlAIn.Worker.Import`; `MerlAIn.Api.Campaign` and `MerlAIn.Agent.Designer` reserved) whose instance id equals their name (the import worker appends its `Import__WorkerInstance`), and logs come from `MerlAIn.Api`, from `MerlAIn.Worker.Import` in the worker, or from `MerlAIn.Api.Search` in the search service ([ADR 0009](planning/adrs/0009-noms-stables-des-services-observabilite.md), accepted). |
| OCR and images | OCR is part of the first milestone. Image search (by visual description, similar images) comes later. |
| PDF and OCR libraries | .NET libraries (2026-12-30): PdfPig for PDF text, PDFtoImage to render scanned pages, Tesseract for OCR. As built, OCR runs the Tesseract command-line tool installed in the app image (`fra` and `eng`) rather than the TesseractOCR package first named. Docling is the fallback if tests on the real book or the scanned test document fail. |
| Passage blocks | Split at heading levels 1 to 3, keeping `h1`, `h2` and `h3` on each indexed passage. Font size stays the fallback when a book has no bookmarks ([ADR 0008](planning/adrs/0008-import-pdf-et-decoupage-par-titres.md)). |
| Question splitting | The agent splits a question into several search intents and merges their results (agentic retrieval; [ADR 0007](planning/adrs/0007-retrieval-agentique-multi-intention.md)). |
| Conversations | Replaced on 2027-01-01 by [ADR 0012](planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md) (accepted, not built yet): kept 30 days after the last exchange, in the database, encrypted per account. Until then, as built: server memory for the sign-in session only ([ADR 0006](planning/adrs/0006-conversations-limitees-a-la-session.md), superseded). |
| Partial OCR | Successful pages are searchable; the book is flagged as partial (addendum, E3). |
| Markdown review | None in the first milestone: an imported book is searchable without review or approval (E5). |
| Build order | Agent on synthetic text, then the real book, then the web interface (E8). DevUI is no longer required (2026-12-30); Microsoft Agent Framework stays. |
| Campaigns, first milestone | No campaigns or campaign entities; the creature card from the book stays in (E12). |
| Library and campaigns, later | Books are common to all signed-in users; campaign assets stay in their campaign. Linking books to a campaign limits search there. A GM is a player who created a campaign or was promoted; a campaign has one or more GMs. |
| Open source | Usable by anyone later: self-hostable, provider-neutral, under the [MIT license](../LICENSE). |
| Proportionality | A homebrew side project run locally: requirements, security and architecture stay proportionate. No anti-CSRF token and no separate Compose networks ([Core PRD](product/prd/merlain-core-prd.md), DD-MC-004). |

ADRs 0001 to 0005 record choices the GM made in a session; the GM accepted them on 2026-12-30,
with ADR 0002 lightened for a home setup. ADRs 0006 to 0008, written from the GM's requests, were
accepted on 2026-12-31. ADR 0012, written from the GM's request of 2027-01-01, was accepted the
same day and supersedes ADR 0006.

Accepted earlier, for the campaign slice: [identity, membership and publication
policies](decisions/first-campaign-policies.md).

**Rule for this public repository:** no book content (PDF, text, card sheets, page images,
indexes), no secret, no personal data. Each user imports their own copy.

## Proposed, not confirmed

- The rest of the [UX plan](design/ux/ux-studio-console-plan.md) order: documents and tablet
  prototype before the decided build order, then a cockpit prototype and one NPC path end to
  end after it.
- Automatic links stay visible and can be undone; doubts are gathered at the end of a story.
- Storage and search: PostgreSQL with Meilisearch is in use. The comparison with PostgreSQL with
  pgvector planned before definitive code has not been run
  ([#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)).
- Sheet safety: an unfound value shows « non trouvé », the original page image is the check,
  and a manual correction survives a new extraction.
- The recommended option of each open choice from C1 to C14, in the table below.

## Simulated in the mock

- All book content: « Les Chroniques de Brumelune », its rules, pages, bestiary entry and
  card values are invented. The page is HTML, not a PDF.
- Question understanding is keyword matching. No model, backend or network call.
- Raconter is one pre-written scene with invented confidences (80 % threshold; merchant 62 %,
  village 46 %, Gimli 88 %). Campaign data and graph are invented.
- « Le livre ne le dit pas » and the clarification choices are pre-written.

## Open

### Review 2 of the mock (P20)

| Id | Severity | Finding | State |
| --- | --- | --- | --- |
| RV-001 | Medium | In portrait the cited page opens below the chat, off screen. Measured at load: passage fully visible at 1180×820, 44 % at 768×1024, not visible at 390×844. The harness check passes only because an earlier check leaves the window scrolled. | **Placement to decide.** Options: (A) scroll to the page on opening; (B) shrink the chat and enlarge the page panel; (C) accept and document the limit. None chosen. |
| RV-002 | Low | No check covers « card opened from the Graph tab, then a rule question from the Chat tab ». The behaviour was probed and is correct. | To implement, with the task that follows RV-001. |
| RV-003 | Low | The proof that the order checks catch the old order cannot be replayed (pre-P20 copy not kept). | Follow-up. |
| RV-004 | Low | Two « Interprétation » labels in a row and « plus haut » can be read two ways. | Follow-up: judge on a tablet. |
| RV-005 | Low | The two labels that separate interpretation from book text are very small. | Follow-up: judge on a tablet. |

Also to judge on the tablet: the « à vérifier dans le livre » badge and the « inventé » banner.
Never tried: a real tablet, touch keyboard, mouse hover or screen reader.

### UX plan choices C1 to C14

All are listed as awaiting the user in the [plan](design/ux/ux-studio-console-plan.md), which
says it is not ready to implement until C1 to C4, C6, C9 and a typed « go » are in (C11 and C13
before card extraction).

| Choice | Question | Session recommendation | Note |
| --- | --- | --- | --- |
| C1 | Canon and automatic linking: always validate, link as « proposed » above the threshold, or accept automatically | Proposed link, validated in batch | The GM asked for automatic linking; the blueprint asks for validation before canon. |
| C2 | Tablet everywhere, tablet for rules and console with a desktop Studio, or desktop first | Middle option | The GM asked for tablet first. |
| C3 | What gates the chat: the DevUI-first PRD, or issues #3 to #5 first | DevUI-first PRD | **Answered on 2026-12-29:** the agent on synthetic text first ([addendum, E8](product/prd/merlain-rulebook-mvp-requirements-addendum.md#4-écarts-et-points-à-trancher)). DevUI dropped on 2026-12-30. |
| C4 | Tablet access: protected local network, or loopback only | Local network with access code and encryption | **Answered on 2026-12-29:** local network, one local account, HTTPS through the operator's reverse proxy, no access code ([ADR 0002](planning/adrs/0002-protection-acces-comptes-locaux.md)). |
| C5 | UI stack: Next.js or React and Vite | React and Vite | **Answered on 2026-12-29:** React and Vite. |
| C6 | Agent language: Python or .NET | Python | **Answered on 2026-12-29:** .NET. |
| C7 | Book edition, language, and whether a text PDF exists | None | Title named; an earlier plan recorded 2nd edition, third printing. |
| C8 | Cockpit prototype after the web interface, or in parallel | After | |
| C9 | The PRD's generation priority: postpone, or full before the cockpit | Postpone; NPC only | |
| C10 | Identity for the NPC path: one local GM, or accounts and roles | One local GM, accounts before any player | The first milestone has one local account (ADR 0002). |
| C11 | Which entities get a card: creatures only, or more | Creatures only | **2026-12-31:** characters, places and other entities are wanted too; the first milestone keeps the creature card. |
| C12 | Occurrence search with a single field | « All occurrences » link and fallback | Asked for earlier by the GM; the concept review left Ctrl+F out of the first screen. |
| C13 | Cards usable at once marked « non vérifié », or all reviewed first | Usable, corrected over time | |
| C14 | Cited page while a card is open: replace it, keep the card, or card in the chat column | Card in the chat column | **Answered for the mock:** the page replaces the card. Confirm for the product. |

### Other open points

- Book edition, language, card fields, and lawful digital text for it. The creature card is not
  built, since its fields are not defined.
- A French question and its English equivalent can return different pages; not measured on a
  question set yet ([#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)).
- The « under 20 seconds » target is not confirmed, and no real question has been timed. A model
  turn is bounded at 120 seconds, after which the passages are shown.
- Still without an ADR: storage and search for retrieval, models and embeddings, language and
  interface, and deployment and secrets
  ([addendum, section 5](product/prd/merlain-rulebook-mvp-requirements-addendum.md#5-décisions-darchitecture)).
- Access for non-browser clients (CLI or targeted MCP servers) needs an ADR before the first one
  ([writing a client](api/ecrire-un-client.md)).
- Backup is left to the host, with no procedure or restore trial from the project
  ([ADR 0004](planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md)). The configuration page lists
  the [persistent volumes](configuration.md#persistent-data), but the NFS limits of ADR 0004 are
  not on the site yet; the README only warns about Garage's metadata
  ([#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26)). The backup methodology is a
  topic of its own, outside the first milestone
  ([#29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29)).
- The first book has selectable text. OCR runs only on its artwork pages; no fully scanned book
  has been tried and the quality of recognised text has not been assessed.
- Books can't be removed yet; removal is planned in milestone 1
  ([#41](https://github.com/CoffeesoftDotDev/MerlAIn/issues/41)).
- The first milestone has no ready-made HTTPS: the tablet needs to trust the certificate of
  the operator's proxy.
- The fields and milestone of the other entity cards (characters, places and the like,
  FR-GRM-016) are not decided.
- Which module campaigns, chronicles and character sheets belong to is not decided
  ([Core PRD](product/prd/merlain-core-prd.md)).
- Occurrence search (C12) is in neither module PRD.
- ADR 0011 leaves two follow-ups open, not decided: a
  retry on a transport failure, or a fail-fast window, in the client of the search service (after a
  restart of its sidecar alone, about half of the calls fail for 60 s on Podman).
- Wording in accepted records that no longer matches the code: ADR 0006 says message
  capture is disabled (it is opt-in, off by default); ADR 0009 lists book removal among the search
  spans (they cover indexing, replacing and searching sections); ADR 0002 limits HTTP sign-in to
  development (it is allowed from the same machine when enabled, the Compose default). The
  [vision PRD v0.1](product/prd/merlain-prd-v0.1.md) still describes a personal library and
  leaves the rules for the last GM to be approved.
- The telemetry export race can make CI fail (see above).

## Wanted but not planned

- **Browse the whole rulebook** linked to what is shown, with the cited page preselected. Said
  in answer to RV-001: « Je veux avoir la possibilité de parcourir l'ensemble du livre de règle
  associé à ce qui est présenté, mais la page doit être préselectionnée ». **Partly built:** the
  source panel opens on the cited page and offers previous and next pages, a page number, zoom and
  full screen. Not built: a chapter list, and browsing from Préparation.
- **Voice:** a microphone button in the chat to speak in natural language, with no activation
  word. To scope: simulated or browser dictation without an external call; which mode; spoken or
  displayed reply.

## Next steps

1. Measure retrieval on real questions
   ([#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)): the GM writes 5 to 10 French
   and English questions with their expected pages, and some with no answer. Run them with
   `--replay questions.json --ratios 0.5,0.8` in the app container (with the Compose default it goes
   through the search service: see [development](development.md)), decide the hybrid ratio and
   how to handle French questions on an English book, then record the storage and search ADR.
   Keep the question file out of the repository if it quotes the book.
2. Deploy on the local network behind HTTPS and test from the real tablet
   ([#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26)); that also covers the unchecked
   screen sizes of [#25](https://github.com/CoffeesoftDotDev/MerlAIn/issues/25).
3. Define the creature card fields, so that its criteria in #24 and #25 can be built.
4. Remove a book from the library ([#41](https://github.com/CoffeesoftDotDev/MerlAIn/issues/41)).
5. Cockpit direction, later: RV-001 placement, book browsing, and the remaining choices of C1 to
   C14, starting with C1, C2 and C9. Then align the PRDs with the direction.

## Notes from the paused build session

A build session for the text-only milestone was stopped before any code. Recorded then, not
verified or tested: PyPI versions on 2026-12-29 of `agent-framework` 1.29.0,
`agent-framework-openai` 1.19.1, `agent-framework-foundry` 2.1.0, `agent-framework-devui`
1.0.0b261208 (beta), `agent-framework-postgres` 1.0.0a261112 (alpha), `mcp` 2.4.1, `fastmcp`
4.2.12, `fastembed` 0.10.0, `sentence-transformers` 6.3.0, `meilisearch-mcp` 0.7.0. To check:
Responses with application credentials; Meilisearch's experimental MCP route against a small
local adapter; local multilingual embeddings. Merging `feat/scaffolding` (diverged at
`02e1330`) was not tried. The language chosen since is .NET, so these Python package versions
are history only. DevUI, also listed then, is no longer required.

## Not transferred

These stayed on the previous machine and are summarised here or not needed: session
conversations and attachments (the [blueprint](product/RPG_GM_Assistant_Product_UX_Blueprint.md)
is now versioned); the design thinking workspace (see [notes](design/discovery-notes.md); its
canonical-card slide sources were not carried over); the mock's detailed plans, change records
and review logs; the UX plan's separate critique record; older check scripts and screenshots.
`.copilot-tracking/` is ignored by git.

## Map

| Document | Content |
| --- | --- |
| [README](../README.md) | How to run, configure and test the application |
| [HTTP API](api.md) | The OpenAPI contract, sign-in and errors, a command-line example, and the link to the generated API reference (every call) |
| [Writing a client](api/ecrire-un-client.md) | API contract, sign-in and rules, in French |
| [ADRs](planning/adrs/) | Architecture decisions 0001 to 0012, in French |
| [Decision record](decisions/rulebook-chat-first.md) | Direction change and what it departs from |
| [Mock design notes](design/grimoire-tablet-mock.md) | What the mock does, status of each choice, checks |
| [Design thinking notes](design/discovery-notes.md) | Problem, questions, wishes, concepts, evidence gaps |
| [UX plan](design/ux/ux-studio-console-plan.md), [needs](design/ux/rulebook-consultation-needs.md), [screen structure](design/ux/cockpit-and-rules-chat-structure.md) | Proposed, in French |
| [Product blueprint](product/RPG_GM_Assistant_Product_UX_Blueprint.md) | The user's product and UX intent |
| [Core PRD](product/prd/merlain-core-prd.md) | Mandatory module: account, web shell, API, storage, deployment, observability; draft, in French |
| [Grimoire PRD](product/prd/merlain-grimoire-prd.md) | Rulebook module as built and what remains; draft, in French |
| [Rulebook MVP PRD](product/prd/merlain-rulebook-mvp-prd.md) | Historical draft behind the first milestone, superseded by the module PRDs |
| [Requirements addendum](product/prd/merlain-rulebook-mvp-requirements-addendum.md) | Historical: first single-user milestone, gaps with the PRD and architecture subjects; in French |
| ADRs [0001](planning/adrs/0001-stockage-objet-s3.md), [0002](planning/adrs/0002-protection-acces-comptes-locaux.md), [0003](planning/adrs/0003-communications-internes-dapr.md), [0004](planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md) | S3 storage, access protection, Dapr, backup; accepted, in French |
| ADR [0005](planning/adrs/0005-api-first.md) | API first: every capability is an HTTP API operation described by an OpenAPI contract; accepted, in French |
| ADRs [0006](planning/adrs/0006-conversations-limitees-a-la-session.md), [0007](planning/adrs/0007-retrieval-agentique-multi-intention.md), [0008](planning/adrs/0008-import-pdf-et-decoupage-par-titres.md) | Session-only conversations (superseded by 0012), agentic retrieval, PDF import and chunking; 0007 and 0008 accepted, in French |
| ADR [0009](planning/adrs/0009-noms-stables-des-services-observabilite.md) | Stable service names in observability (`MerlAIn.Api.Search`, `MerlAIn.Agent.Chat`, `MerlAIn.Worker.Import`, ...); accepted, in French |
| ADR [0010](planning/adrs/0010-worker-import-pub-sub-dapr.md) | Book import in a separate worker fed by Dapr pub/sub; amends ADR 0003 and adds a process role to ADR 0005; accepted, in French |
| ADR [0011](planning/adrs/0011-service-de-recherche-invocation-dapr.md) | Search engine in a separate service called by Dapr service invocation; adds a second process role to ADR 0005; accepted, in French |
| ADR [0012](planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md) | Conversations kept 30 days, encrypted per account with ASP.NET Core Data Protection; supersedes ADR 0006; accepted, in French |
| [Dapr interactions](architecture/first-campaign/dapr-interactions.md) | Which interactions are synchronous or events, local addressing and failure behavior, measured on the search service; candidates for the campaign workflow |
| [Vision PRD v0.1](product/prd/merlain-prd-v0.1.md), [session memory PRD](product/prd/merlain-session-memory-prd.md) | Broad scope, later modules |

Prepared with AI assistance from the GM's statements and the sessions' records. The product
owner must review it.
