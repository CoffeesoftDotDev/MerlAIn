# MerlAIn

MerlAIn is a planned, administrator-composable assistant for tabletop RPG game masters
and players.

**This branch is specifications-only.** The previous application scaffold, runtime
infrastructure and build tooling have been removed. There is no runnable application,
Docker Compose stack or package installation step here yet. The one exception is a
clickable design prototype with invented content, in [`prototypes/`](prototypes/grimoire-mock/README.md).

## Current direction

The GM resumed the rulebook-chat-first plan: **a chat over the rulebook is the
[first milestone](#first-implementation-milestone)**, and the cockpit (Campaign Studio, Live
GM Console, agent-assisted NPC path) comes after.

**Resuming the work, for example from another machine? Start with the
[handoff](docs/handoff.md):** what is decided, proposed, simulated and open, and the next steps.

- [Decision record](docs/decisions/rulebook-chat-first.md): what changed, what it departs
  from and what remains open.
- [Tablet mock design notes](docs/design/grimoire-tablet-mock.md): decisions taken
  while prototyping, what is wished but not built, and what is unproven.

## Start here

The PRDs below are snapshots restored from the history; `.copilot-tracking/` is ignored by Git
and holds only local workflow records.

| Document | Purpose |
| --- | --- |
| [Handoff](docs/handoff.md) | Entry point to resume the work |
| [Product blueprint](docs/product/RPG_GM_Assistant_Product_UX_Blueprint.md) | Product, UX and agent intent |
| [Rulebook MVP PRD](docs/product/prd/merlain-rulebook-mvp-prd.md) | Draft for the first milestone (from `feat/scaffolding`) |
| [Requirements addendum](docs/product/prd/merlain-rulebook-mvp-requirements-addendum.md) | First single-user milestone and its gaps with that PRD; unapproved draft, in French |
| Architecture decision records: [S3 storage](docs/planning/adrs/0001-stockage-objet-s3.md), [access protection](docs/planning/adrs/0002-protection-acces-comptes-locaux.md), [Dapr](docs/planning/adrs/0003-communications-internes-dapr.md), [backup left to the host](docs/planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md) | Accepted on 2026-12-30; in French |
| [Core PRD](docs/product/prd/merlain-prd-v0.1.md) | Campaigns, characters, permissions, imports, optional AI, exports and acceptance criteria |
| [Session-memory PRD](docs/product/prd/merlain-session-memory-prd.md) | Audio transcription, Graphiti/GraphRAG, Storyteller summaries and orchestration |

The PRDs are reviewed or unreviewed drafts, **not human-approved delivery commitments**. The core
PRD's sections 11 and 14 distinguish confirmed requirements, proposed policies and
missing evidence. Merging documentation does not approve its recommendations.

## Product direction

- An administrator selects the enabled capabilities. Frontend and server composition
  target polyglot services communicating through Dapr, with application services hosted
  locally only (core PRD) and Docker Compose. Dapr comes after the rulebook-chat milestone
  ([ADR 0003](docs/planning/adrs/0003-communications-internes-dapr.md)).
- Configured external dependencies are permitted, including remote Authentik/OIDC,
  data services and AI endpoints. Local application deployment does not mean that
  every dependency or data transfer stays on the same machine.
- GMs and players use local username-or-email/password accounts or OIDC, with
  campaign-scoped permissions and audience-aware content.
- Campaigns support narrative direction, private GM ideas, a shared journal, and
  branching/reconverging chronicles representing scenes or events.
- A reusable character library covers custom NPCs, official-character references and
  potential player characters, including characters not yet placed in a story.
  Campaign incarnations retain their source link without sharing mutable state.
- D&D 5e 2014/2024 and The One Ring 2e use edition-adapted sheets, not a promised full
  rules engine. Text and scanned-PDF imports require human review and respect source rights.
- Optional text AI uses OpenAI-compatible endpoints; image generation has its own
  provider contracts. No Anthropic-specific integration is planned at this stage.
  The manual core must work without AI; player-facing AI publication needs GM approval.
- Generated content is exportable through downloadable files/packages and configurable
  target mappings. FoundryVTT and Roll20 are intended targets, not yet verified native
  integrations. Direct transfer and bidirectional synchronization are out of scope.

Builder, Strategy and Command patterns are to be used where relevant and justified,
not imposed on every component. The PRDs remain authoritative over this summary.

## First implementation milestone

One user asks questions about their own rulebook from a tablet on the local network, and the
answers cite the source pages. **Nothing below is built yet.**

- Import a PDF rulebook in the background, with OCR when needed or on demand.
- Full-text, semantic and hybrid search, across French and English.
- One input field. Answers cite every page used, and the cited page opens beside the
  conversation; when no passage is relevant enough, the app says so.
- Asking for a creature (« gobelin ») shows its card with the associated page.
- Without a model provider, reading the PDF and full-text search keep working.
- One local account, with HTTPS from the operator's own reverse proxy.
- Containers described with Docker Compose from development on.

Image search, campaigns and campaign entities, and other users come later. Build order: an
agent in DevUI on synthetic text, then the real book, then the web interface.

| Area | Choice recorded on 2026-12-29 |
| --- | --- |
| Agent and backend | .NET (the PRD asks for Microsoft Agent Framework and MCP) |
| Web interface | React and Vite |
| Models | Embeddings run locally by default; the remote LLM is configurable |
| Object storage | S3-compatible, Garage by default ([ADR 0001](docs/planning/adrs/0001-stockage-objet-s3.md)) |
| Access | Local account behind the operator's HTTPS proxy ([ADR 0002](docs/planning/adrs/0002-protection-acces-comptes-locaux.md)) |
| Backup | Left to the host; the project ships no tool or procedure ([ADR 0004](docs/planning/adrs/0004-sauvegarde-a-la-charge-de-lhote.md), 2026-12-30) |

Still open: the search engine (PostgreSQL with Meilisearch or with pgvector) and the embedding
model, to be compared in a retrieval prototype, and the handling of deployment secrets.
Requirements and gaps with the PRD are in the
[requirements addendum](docs/product/prd/merlain-rulebook-mvp-requirements-addendum.md).

The work is tracked in the
[Jalon 1 milestone](https://github.com/CoffeesoftDotDev/MerlAIn/milestone/1): issues
[#5](https://github.com/CoffeesoftDotDev/MerlAIn/issues/5) (the starting point) and #21 to #26.
Issues #3, #4 and #6 to #11 stay open outside it, as later campaign work and separate research.
They carry the `deferred` label, as do
[#28](https://github.com/CoffeesoftDotDev/MerlAIn/issues/28), the Dapr foundations planned after
this milestone, and [#29](https://github.com/CoffeesoftDotDev/MerlAIn/issues/29), the backup
methodology to be looked at much later.

## Repository contents

| Path | Contents |
| --- | --- |
| `README.md` | Current project entry point |
| `docs/` | Handoff, decision records, architecture decision records, design notes, product documents and clearly marked historical documentation |
| `prototypes/grimoire-mock/` | Clickable single-file design prototype with invented content, its headless checks and screenshots; no application code |
| `.copilot-tracking/` | Local, git-ignored Copilot workflow records. Records tracked earlier (PRD reviews, research, plans, squad records) remain in Git history up to commit `5b48467` |
| `.github/copilot-instructions.md` | Repository instructions for the RPI workflow |
| `.github/copilot/settings.json` | Offers the HVE Core plugin to everyone who opens the repository |
| `.github/instructions/` | Copilot authoring guidance for .NET, containers, accessibility and AI work |
| `.gitignore` | Repository hygiene, including local secrets and generated-file exclusions |
| `LICENSE` | MIT license |

The [former scaffold README](docs/history/scaffold-readme.md),
[former module guide](docs/history/module-authoring.md) and
[campaign-first readiness guide](docs/history/implementation-readiness.md) are preserved for
provenance. Their commands, architecture and work order are not current instructions. Historical references
to removed files can be examined at
[the pre-cleanup commit 5025421](https://github.com/CoffeesoftDotDev/MerlAIn/tree/5025421320d06162bcde319da9f9b32d1a0e1224).

Documentation is prepared with AI assistance and requires the product and technical
reviews identified in the PRDs.

## License

MerlAIn is released under the [MIT license](LICENSE). The Copilot instruction files in
`.github/instructions/` come from
[github/awesome-copilot](https://github.com/github/awesome-copilot) and keep their
[MIT notice](.github/instructions/LICENSE). Neither licence covers rulebooks or other game
content that you import.
