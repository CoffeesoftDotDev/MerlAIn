---
title: Handoff
description: Start here to resume MerlAIn on another machine with only the cloned repository.
---

# Resume MerlAIn from here

**Snapshot: 2026-12-30.** This page is the entry point for resuming the work with only a clone of
the repository. The conversations, local workflow records and attachments stayed on the
previous machine; what is needed to continue is carried here and in the linked documents.

## Where things stand

- **Application code:** the Jalon 1 rulebook chat is in `src/` and `web/`. Every capability is an
  operation under `/api/v1` ([writing a client](api/ecrire-un-client.md)), and the conversation
  agent reaches the imported books through its `search_rules` tool. The
  [design mock](design/grimoire-tablet-mock.md) (version P20) with invented content remains the
  reference for the cockpit.
- **Requirements and architecture:** the first milestone is single-user and is tested from the
  tablet over the local network
  ([requirements addendum](product/prd/merlain-rulebook-mvp-requirements-addendum.md)). Five
  architecture decision records (ADRs) were accepted on 2026-12-30.
- **Direction:** a chat over the rulebook first, the cockpit (Campaign Studio, Live GM Console)
  after. See the [decision record](decisions/rulebook-chat-first.md).
- **UX plan:** [proposed](design/ux/ux-studio-console-plan.md), waiting for choices C1 to C14
  (C3 to C6 are answered).
  Nothing from it is implemented.
- **Mock review:** the second review of P20 found one medium and four low findings (below).
- **Work tracking:** the first milestone is tracked in the GitHub
  [Jalon 1 milestone](https://github.com/CoffeesoftDotDev/MerlAIn/milestone/1):
  [#5](https://github.com/CoffeesoftDotDev/MerlAIn/issues/5) (project skeleton, ready now) and
  #21 to #26. Issues #3, #4 and #6 to #11 stay open outside it. #3, #4 and #6 to #9 are campaign
  work: review them against the current decisions before starting. The
  [readiness guide](history/implementation-readiness.md) that ordered them is archived. All of
  #3, #4 and #6 to #11 carry the `deferred` label, as do
  [#28](https://github.com/CoffeesoftDotDev/MerlAIn/issues/28) (Dapr foundations, after the
  milestone) and [#29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29) (backup
  methodology, much later).
- **Branches:** `feat/scaffolding` (PR #13, DevUI-first rulebook PRD) is not merged into `main`.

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
3. Open `prototypes/grimoire-mock/grimoire-maquette.html` in a browser.
4. Optionally run the checks (Node.js 22 or later and Microsoft Edge); see
   [Checking it again](design/grimoire-tablet-mock.md#checking-it-again). On 2026-12-29 they
   ended with `PASS: 89 checks`.
5. **Services:** nothing to deploy yet. Docker Compose is meant to serve from development
   on. The owner's own instance takes its service dependencies from the `Justrebl/homelab`
   repository (private; you need access to it).

Machine-specific, to check again: the old machine's records disagree about a container engine
(one found none, a later one found Podman). The GM confirmed access to Azure AI Foundry; the
deployment and its API behaviour are still to try. Keep credentials out of the repository
(`.env` is ignored).

## Decided

| Decision | Detail |
| --- | --- |
| Order of work | Rulebook chat first, cockpit after. The GM is the first user; players come later. |
| Two modes | **Préparation** (Raconter, graph, entity card; no chat) and **Assistance in-game** (chat, graph, rule page or card; no Raconter). One campaign graph. |
| One input field | No « Chercher » / « Demander ». The Grimoire guesses the answer form and asks only when it really hesitates. |
| Answer order | For an answer with a form (number with conditions, cases, steps, yes or no): « Interprétation du Grimoire · [forme] » comes first, then « Le livre dit : » and the quote, then « Interprétation : » and the reference. Answers without a form are unchanged (quote, then interpretation). |
| Goblin exception | « gobelin » shows the creature card with fixed fields and the associated page; card and page stand for the quote. The GM wants all the card's information visible. |
| Source page | A cited page opens beside the conversation without a tap and **replaces an open entity card** (confirmed in the mock as it is). |
| Conversations | The GM's conversations are not stored (2026-12-30): they live in the server's memory for the sign-in session and are gone after sign-out, session expiry or a restart. |
| Device and book | Tablet first. The first book is a PDF with selectable text; the GM named « The One Ring (Hobbit) ». French and English books. |
| Model and rights | A remote model may receive book excerpts. Homebrew use of the GM's own copy, including card extraction and page display: the GM's declaration, not legal advice. |
| Raconter | Preparation and recap, not play. Above a confidence threshold link automatically, otherwise ask. Flag an undescribed branch, invent nothing. Resolve descriptions, not only names. |
| Graph and trail | Colour and icon per entity type, navigation trail, Chat and Graph as independent starting points. |
| Mock test timer | Removed. |
| Services | The owner's own instance takes its dependencies from `Justrebl/homelab`. |
| First milestone | Single user. Includes a deployed instance on the local network, tested from the tablet. Docker Compose is used from development on, then by anyone who wants simpler deployment. The owner's own host (an LXC) is personal setup, not a project requirement. |
| Object storage | S3-compatible. Garage is provided by default; an existing S3 service can be used instead ([ADR 0001](planning/adrs/0001-stockage-objet-s3.md)). |
| Access, first milestone | One local account. HTTPS comes from the operator's own reverse proxy; the project ships none ([ADR 0002](planning/adrs/0002-protection-acces-comptes-locaux.md)). |
| Service communication | Dapr is the target, introduced after the first milestone ([ADR 0003](planning/adrs/0003-communications-internes-dapr.md)). |
| Language and interface | .NET for the agent and backend; React and Vite for the web interface. |
| Models | Embeddings run locally by default; the remote LLM is configurable. |
| OCR and images | OCR is part of the first milestone. Image search (by visual description, similar images) comes later. |
| PDF and OCR libraries | .NET libraries (2026-12-30): PdfPig for PDF text, PDFtoImage to render scanned pages, TesseractOCR for OCR. Docling is the fallback if tests on the real book or the scanned test document fail. Not tried yet. |
| Partial OCR | Successful pages are searchable; the book is flagged as partial (addendum, E3). |
| Markdown review | None in the first milestone: an imported book is searchable without review or approval (E5). |
| Build order | Agent on synthetic text, then the real book, then the web interface (E8). DevUI is no longer required (2026-12-30); Microsoft Agent Framework stays. |
| Campaigns, first milestone | No campaigns or campaign entities; the creature card from the book stays in (E12). |
| Library and campaigns, later | Books are common to all signed-in users; campaign assets stay in their campaign. Linking books to a campaign limits search there. A GM is a player who created a campaign or was promoted; a campaign has one or more GMs. |
| Open source | Usable by anyone later: self-hostable, provider-neutral, under the [MIT license](../LICENSE). |

ADRs 0001 to 0005 record choices the GM made in a session; the GM accepted them on 2026-12-30,
with ADR 0002 lightened for a home setup.

Accepted earlier, for the campaign slice: [identity, membership and publication
policies](decisions/first-campaign-policies.md).

**Rule for this public repository:** no book content (PDF, text, card sheets, page images,
indexes), no secret, no personal data. Each user imports their own copy.

## Proposed, not confirmed

- The rest of the [UX plan](design/ux/ux-studio-console-plan.md) order: documents and tablet
  prototype before the decided build order, then a cockpit prototype and one NPC path end to
  end after it.
- Automatic links stay visible and can be undone; doubts are gathered at the end of a story.
- Technical candidates: Meilisearch, Foundry as the first configurable model profile. For storage
  and search, PostgreSQL with Meilisearch is to be compared with PostgreSQL with pgvector. None
  was assembled or tested.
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
| C11 | Which entities get a card: creatures only, or more | Creatures only | |
| C12 | Occurrence search with a single field | « All occurrences » link and fallback | Asked for earlier by the GM; the concept review left Ctrl+F out of the first screen. |
| C13 | Cards usable at once marked « non vérifié », or all reviewed first | Usable, corrected over time | |
| C14 | Cited page while a card is open: replace it, keep the card, or card in the chat column | Card in the chat column | **Answered for the mock:** the page replaces the card. Confirm for the product. |

### Other open points

- Book edition, language, card fields, and lawful digital text for it.
- The « under 20 seconds » target is not confirmed, and no real question has been timed.
- Still without an ADR: storage and search for retrieval, models and embeddings, resilient import
  and OCR, language, interface, agent and MCP, and deployment and secrets
  ([addendum, section 5](product/prd/merlain-rulebook-mvp-requirements-addendum.md#5-décisions-darchitecture)).
- Backup is left to the host, with no procedure or restore trial from the project
  ([ADR 0004](planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md)). The installation guide still
  has to list the volumes and the NFS limits before real data
  ([#26](https://github.com/CoffeesoftDotDev/MerlAIn/issues/26)). The backup methodology is a
  topic of its own, outside the first milestone
  ([#29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29)).
- The first book has selectable text, so testing OCR needs a scanned test document.
- The [TesseractOCR package](https://www.nuget.org/packages/TesseractOCR/) ships the Linux OCR
  libraries without their other native dependencies, so the project's container image has to
  provide them. Proposed starting point, from documentation only and not tried: the .NET Alpine
  image, Alpine's `tesseract-ocr` package to bring in those dependencies (as the package's README
  advises), and the
  [full ICU data](https://github.com/dotnet/dotnet-docker/blob/main/samples/enable-globalization.md)
  so .NET handles French text (OCR itself does not need it). OCR language data comes from the
  `TesseractOCR.Languages.French` and `TesseractOCR.Languages.English` NuGet packages. The bundled
  Alpine builds come from Alpine edge, so a trial has to confirm they load on the image's stable
  Alpine.

  ```dockerfile
  FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
  RUN apk add --no-cache tesseract-ocr icu-data-full icu-libs
  ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
  ```

  On Debian or Ubuntu images this is less direct: the package's glibc builds need recent
  conda-forge libraries that distribution packages may not satisfy.
- The first milestone has no ready-made HTTPS: the tablet needs to trust the certificate of
  the operator's proxy.
- The [rulebook PRD](product/prd/merlain-rulebook-mvp-prd.md) still says the book is
  unidentified and does not cover card extraction or occurrence search.
- That PRD also still blocks activation after a partial OCR failure and requires a Markdown review;
  amend it for E3 and E5.
- A banner at the top of that PRD lists where the addendum prevails for the first milestone. Only
  the access requirements (CON-MVP-004, NFR-MVP-001) were rewritten, in version 0.3.0.

## Wanted but not planned

- **Browse the whole rulebook** linked to what is shown, with the cited page preselected. Said
  in answer to RV-001: « Je veux avoir la possibilité de parcourir l'ensemble du livre de règle
  associé à ce qui est présenté, mais la page doit être préselectionnée ». To scope: the eight
  simulated pages or a larger invented book; page turning, chapter list, or both; in-game only or
  also in Préparation. The mock cannot turn pages.
- **Voice:** a microphone button in the chat to speak in natural language, with no activation
  word. To scope: simulated or browser dictation without an external call; which mode; spoken or
  displayed reply.

## Next steps

1. Start the build with the project skeleton
   ([#5](https://github.com/CoffeesoftDotDev/MerlAIn/issues/5)). Then choose an embedding model
   and compare Meilisearch with pgvector
   ([#22](https://github.com/CoffeesoftDotDev/MerlAIn/issues/22)).
2. Try the mock on a real tablet: the five questions, portrait with the keyboard open, label
   legibility. Note 5 to 10 real questions with their page and the time taken on paper, without
   copying book text into the repository.
3. Decide RV-001 placement and the scope of book browsing, then ask for a plan (`/rpi
   phase=plan`); it needs your « go » before implementation. Include the RV-002 check.
4. Answer the remaining choices of C1 to C14, starting with C1, C2 and C9.
5. Confirm the book edition and language (C7).
6. Align the PRDs with the direction.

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
| [Decision record](decisions/rulebook-chat-first.md) | Direction change and what it departs from |
| [Mock design notes](design/grimoire-tablet-mock.md) | What the mock does, status of each choice, checks |
| [Design thinking notes](design/discovery-notes.md) | Problem, questions, wishes, concepts, evidence gaps |
| [UX plan](design/ux/ux-studio-console-plan.md), [needs](design/ux/rulebook-consultation-needs.md), [screen structure](design/ux/cockpit-and-rules-chat-structure.md) | Proposed, in French |
| [Product blueprint](product/RPG_GM_Assistant_Product_UX_Blueprint.md) | The user's product and UX intent |
| [Rulebook MVP PRD](product/prd/merlain-rulebook-mvp-prd.md) | Unapproved draft behind the first milestone |
| [Requirements addendum](product/prd/merlain-rulebook-mvp-requirements-addendum.md) | First single-user milestone, gaps with the PRD and architecture subjects; unapproved draft, in French |
| ADRs [0001](planning/adrs/0001-stockage-objet-s3.md), [0002](planning/adrs/0002-protection-acces-comptes-locaux.md), [0003](planning/adrs/0003-communications-internes-dapr.md), [0004](planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md) | S3 storage, access protection, Dapr, backup; accepted, in French |
| ADR [0005](planning/adrs/0005-api-first.md) | API first: every capability is an HTTP API operation described by an OpenAPI contract; accepted, in French |
| [Core PRD](product/prd/merlain-prd-v0.1.md), [session memory PRD](product/prd/merlain-session-memory-prd.md) | Broad scope, later |

Prepared with AI assistance from the GM's statements and the sessions' records. The product
owner must review it.
