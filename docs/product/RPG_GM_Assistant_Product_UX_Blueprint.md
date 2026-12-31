# RPG GM Assistant — Product, UX & Agentic Architecture Blueprint

**Module scope:** long-term vision spanning future modules. Its rulebook lookup is delivered by
[MerlAIn Grimoire](prd/merlain-grimoire-prd.md), on [MerlAIn Core](prd/merlain-core-prd.md).

**Status:** Design brief for GitHub Copilot project space  
**Purpose:** Guide iterative implementation of a polished, extensible, AI-native Game Master's assistant.  
**Initial campaign targets:** Dungeons & Dragons 5e and a Hobbit / Middle-earth-inspired campaign.  
**Core requirement:** Do not hard-code a single RPG ruleset, setting, or agent framework.

## 1. Product vision

Build a **Game Master's cockpit**, not merely an AI chatbot or generic node-based workflow editor. The product helps a GM prepare campaigns, manage an evolving fictional world, and run sessions with fast, contextual assistance from purpose-built AI agents.

The user-facing experience has two connected modes:

1. **Campaign Studio (preparation):** Worldbuilding, lore, characters, locations, factions, plots, encounters, maps, timelines, assets, session preparation, and agent-generated proposals.
2. **Live GM Console (at the table):** Fast search, session timeline, initiative or system-specific encounter tracking, NPC reference, rules lookup, improvisation, quick notes, agent suggestions, and controlled canon updates.

The same persistent campaign knowledge underlies both modes. The UI should foreground **campaign artifacts and GM decisions**, not raw agent conversations.

### Product principles

- **GM in control:** AI suggestions never silently become campaign canon.
- **System-agnostic core:** A campaign selects a ruleset adapter and optionally a setting pack; neither dictates the core domain model.
- **Creative but trustworthy:** Separate established canon, private GM secrets, proposed content, and actual session events.
- **Fast during play:** Keyboard-friendly, responsive, low-friction, compact information density, graceful degradation if agents are slow or offline.
- **Progressive disclosure:** Show useful results first; reveal reasoning summaries, tool activity, provenance, and execution traces when needed.
- **Persistent continuity:** Agents can use approved campaign knowledge without inventing that past events happened.
- **Modular growth:** Add new agents, RPG systems, integrations, and visualization types without redesigning the entire app.

## 2. Target personas and jobs

**Primary:** Game Master preparing and running a tabletop campaign.

Jobs to be done:
- Create and organize a campaign's world, factions, locations, NPCs, and plot threads.
- Generate or revise campaign material with a specialist agent and approve it.
- Prepare a playable session with scenes, hooks, contingencies, and encounter notes.
- Quickly retrieve the right information mid-session without spoiling GM-only secrets.
- Track player decisions, outcomes, and changes to the world.
- Turn rough session notes into proposed updates for future sessions.
- Switch between campaigns with different mechanics and tone without mixing their lore.

**Future persona:** Player, with a separate permission-controlled, spoiler-safe view. Do not expose GM-only content by default.

## 3. Information architecture

### Global shell

- Campaign switcher, global search / command palette, current mode, recent activity, user settings.
- Sidebar: Overview, World & Lore, Characters, Locations, Factions, Story Arcs, Quests, Encounters, Sessions, Maps, Timeline, Assets, Agent Workshop, Campaign Settings.
- Navigation is contextual: ruleset-specific sections (e.g. combat) appear only when supported.
- Main content is artifact-first, with optional right-side contextual AI panel.

### Campaign Studio

**Overview:** Campaign hero, next session, unresolved story threads, recent changes, suggested preparation tasks, quick actions.

**Entity detail:** Structured fields, prose, relationships, links, version history, provenance, secrets, and contextual agent actions. For example, an NPC includes motivations, secrets, known facts, faction ties, locations, appearances, and session references.

**World Knowledge Graph:** Navigable relationships between NPCs, places, factions, events, quests, and clues. Graph view complements, rather than replaces, conventional search and lists.

**Agent Workshop:** Ask specialists to propose content; review structured diffs and accept, revise, reject, or save as draft. Optional workflow visualization for complex multi-agent operations.

### Live GM Console

- Persistent compact session header: campaign, session number, elapsed time, active scene, quick note capture.
- Three responsive zones: **scene / timeline**, **current context** (NPCs, locations, encounters), **AI assistance / quick actions**.
- Keyboard command palette and pinned reference cards.
- Quick actions: introduce NPC, recall lore, improvise dialogue, generate a complication, check a rule, summarize events, record an outcome.
- Mechanics panels are ruleset-driven; D&D initiative and conditions must not be imposed on a Middle-earth ruleset that uses different mechanics.
- Clearly indicate agent activity and whether generated output is merely a suggestion.
- Save session events as observations first; propose canon changes at session end.

## 4. Visual design direction

**A modern, premium, dark fantasy-inspired SaaS interface**, not a medieval parchment UI everywhere.

- Base: deep charcoal / slate, subtle layered surfaces, restrained warm gold or copper accent, muted jewel tones.
- Typography: clean, highly readable UI sans-serif; optional expressive serif for campaign headings and lore excerpts.
- Atmosphere: campaign cover art, tasteful maps, subtle texture, small fantasy motifs; avoid visual noise in editing and live play.
- Components: elegant cards, tabs, command palette, split panes, breadcrumbs, badges for meaningful status only, contextual drawers, rich editors, entity relationship chips.
- Light theme and accessible contrast should remain possible.
- Responsive: desktop-first Studio, tablet-friendly Live Console, essential mobile quick-reference and notes.
- Motion: subtle transitions, streaming feedback, and execution states; respect reduced-motion preferences.
- The UI should communicate hierarchy through spacing, typography, and layout rather than decorative borders.

### Suggested screen concepts

1. **Campaign Dashboard:** evocative banner, upcoming session, open plot threads, world activity, agent suggestions.
2. **NPC Workspace:** portrait/art placeholder, structured identity, secrets, relationships, appearances, chat/context panel.
3. **Story Arc Board:** narrative stages, branches, unresolved hooks, linked characters and events.
4. **World Graph:** connected lore with filtering, search, and contextual detail panel.
5. **Session Prep:** editable scenes, contingencies, encounters, relevant lore, export/print.
6. **Live Console:** session timeline, active scene, encounter widget, pinned references, compact agent panel.
7. **Agent Review:** proposed artifact diff, citations/provenance, approve/reject/edit controls.
8. **Campaign Settings:** ruleset, setting, system capabilities, safety/privacy, integrations, agent permissions.

## 5. Agent model

Agents are specialized collaborators, not separate disconnected chatbots. Begin with a small roster and expand as real needs emerge.

| Agent | Responsibility | Typical output |
|---|---|---|
| Campaign Orchestrator | Route user goals to relevant specialists, coordinate proposals, manage context | Multi-step plan, consolidated proposal |
| World & Lore Agent | World history, geography, cultures, factions, consistency | Location/faction/lore draft, contradiction warning |
| Narrative Agent | Arcs, hooks, mysteries, consequences, pacing | Story beats, branching options |
| NPC Agent | Personalities, motives, relationships, dialogue | Structured NPC proposal, dialogue suggestions |
| Encounter Agent | Challenges, encounters, pacing, difficulty appropriate to ruleset | Encounter proposal, optional mechanics |
| Rules Agent | Ruleset-specific lookups and explanations from authorized reference material | Answer with source, edition, uncertainty |
| Session Scribe | Convert session notes into events, recap, proposed continuity changes | Recap, event list, canon update suggestions |
| Continuity Agent | Check consistency with approved facts and prior sessions | Conflicts, missing context, suggested reconciliation |

### Agent interaction contract

Each agent receives: campaign ID, current mode, authorized scope, ruleset adapter, setting context, relevant approved facts, and user intent.

Each agent returns structured output where possible:
- `proposalId`, `agentId`, `campaignId`, `artifactType`, `operation` (create/update), `targetArtifactId?`
- `title`, `summary`, `content`, `relatedEntityIds`, `evidenceRefs`, `uncertainties`
- `status` (draft/proposed/approved/rejected), `createdAt`, `provenance`

Do not treat agent output as canon until approved by the GM. High-impact operations should show a preview/diff. Never allow a generated NPC secret to leak into player-visible output.

## 6. Campaign memory and data model

Treat campaign artifacts as durable structured entities, with rich-text notes attached, rather than storing everything only as chat history or vector embeddings.

**Core entities:** Campaign, RuleSystem, SettingPack, Character/NPC, Location, Faction, Quest, StoryArc, Scene, Encounter, Item, Event, Session, Note, Asset, Relationship, AgentProposal, SourceReference.

Recommended shared metadata:
- Stable IDs, campaign ownership, entity type, timestamps, revision/version.
- Visibility: `gm_private`, `player_safe`, or configurable granular permissions.
- Knowledge status: `established`, `proposed`, `rumor`, `disputed`, `retconned`.
- Provenance: manual entry, imported source, approved agent proposal, recorded session event.
- Tags, relationships, links to source material, ruleset-specific extensions.

**Memory layers:**
1. Authoritative campaign entities and approved facts.
2. Session event log, including what was actually observed or decided.
3. GM-only secrets, hypotheses, and future plans.
4. Imported setting/rules references with source metadata and permissions.
5. Search indexes / embeddings derived from the above, never a replacement for the authoritative store.

**Canon update workflow:** Agent suggestion -> draft artifact -> GM review -> validation/consistency checks -> approved revision -> searchable campaign memory. Session notes follow a similar review workflow.

Include entity versioning, rollback, duplicate detection, conflict resolution, and scoped retrieval. Enforce authorization and spoiler filtering before context is passed to agents, not merely in the frontend.

## 7. Extensible RPG system architecture

**Important:** D&D 5e and a Hobbit-inspired campaign are initial examples, not the only supported games.

Keep these concerns independent:
- **Ruleset adapter:** Mechanics, dice, character schema, resources, encounters, conditions, advancement, rule lookup.
- **Setting pack:** Lore, places, factions, themes, terminology, allowed content, aesthetic defaults.
- **Campaign:** Specific GM-owned narrative state, characters, sessions, custom rules, and house rules.

Do not assume that a Hobbit-based campaign uses a specific published RPG system. It might use *The One Ring*, a 5e-compatible Middle-earth adaptation, or homebrew rules. The GM must select or define the mechanics separately from the Middle-earth setting.

### Example adapter interface (conceptual)

```ts
interface RPGSystemAdapter {
  id: string;
  name: string;
  version: string;
  capabilities: {
    initiative: boolean;
    tacticalCombat: boolean;
    spells: boolean;
    conditions: boolean;
    travel: boolean;
    customResources: boolean;
  };
  getCharacterSchema(): unknown;
  getEncounterSchema(): unknown;
  getDiceMechanics(): unknown;
  validateCharacter(input: unknown): ValidationResult;
  validateEncounter(input: unknown): ValidationResult;
  getAvailableActions(context: unknown): ActionDefinition[];
}
```

This is an illustrative contract, not a required implementation signature. Favor schema-based extension points and typed validation.

### Initial adapters

**D&D 5e:** Explicitly choose supported edition/revision (2014, 2024, or both). Character stats, proficiency, skill checks, spells, combat, initiative, conditions, encounter prep, dice. Do not mix rules revisions without labels. Respect licensing and available rules sources.

**Hobbit / Middle-earth campaign:** Setting pack for Middle-earth-inspired geography, travel, cultures, factions, atmosphere, and lore. Mechanics adapter remains selectable. If using a licensed system, support it through legally obtained reference data or GM-provided materials, not assumed copied rulebooks.

**Future:** Custom/homebrew system designer with declarative attributes, dice formulas, resource tracks, and rule modules. Build this after validating the first two experiences.

## 8. Suggested frontend and platform approach

These are recommendations, not mandatory dependencies:

- **Next.js + React + TypeScript:** Web app shell, routing, server integration.
- **Tailwind CSS + shadcn/ui:** Design system and consistent polished components.
- **assistant-ui:** Composable chat/agent conversation UI and streaming.
- **CopilotKit / AG-UI patterns:** Agent-to-frontend interactions, generative UI, shared state, human-in-the-loop experiences. Validate fit with selected agent runtime.
- **React Flow:** Relationship graphs, branching stories, optional agent workflow views.
- **Rich text editor:** Tiptap or similar for editable lore and session notes.
- **Persistent store:** Relational database for authoritative entities and revisions; full-text and optionally vector search for retrieval.
- **Agent runtime:** Pluggable service boundary; choose framework after testing required tools, streaming, persistence, and approvals. Do not couple domain objects to a single orchestration SDK.

Nonfunctional needs: authorization, audit trail, backups/export, observability, performance, accessibility, data portability, and prompt-injection defenses for imported lore and external tools.

## 9. Reference products and code

Use these as inspiration, not instructions to copy designs, content, branding, or proprietary assets. Check current licenses and repository status before reuse.

### RPG / knowledge experience
- **LegendKeeper:** https://www.legendkeeper.com/ — worldbuilding, maps, interconnected lore, campaign information architecture.
- **Kanka:** https://kanka.io/ — structured campaign entities, relationships, timeline and navigation. Repository: https://github.com/ilestis/miscellany
- **Obsidian:** https://obsidian.md/ — linked notes, search, graph navigation, personal knowledge management.
- **Foundry VTT:** https://foundryvtt.com/ — at-table operations, actors, scenes, encounters, extensibility.

### AI-native UI / open-source implementation
- **CopilotKit:** https://github.com/CopilotKit/CopilotKit/tree/main/examples — agentic frontend, generative UI, canvas, shared state, approvals. Research Canvas: https://github.com/CopilotKit/CopilotKit/tree/main/examples/showcases/research-canvas/agent ; Generative UI: https://github.com/CopilotKit/CopilotKit/tree/main/examples/showcases/generative-ui
- **assistant-ui:** https://github.com/assistant-ui/assistant-ui — polished streaming chat and composable React primitives; examples: https://www.assistant-ui.com/examples
- **React Flow:** https://reactflow.dev/ — visual relationship and workflow canvas.
- **Langflow:** https://github.com/langflow-ai/langflow — visual agent orchestration, playground, workflow UX.
- **n8n:** https://n8n.io/workflows/categories/ai/ — workflow discovery, templates, integration and execution UX.
- **LangGraph Studio:** https://docs.langchain.com/langgraph-platform/langgraph-studio — agent execution inspection, debugging, graph states.
- **LangGraphics:** https://github.com/proactive-agent/langgraphics — open-source live LangGraph execution visualization.
- **Vercel Chatbot:** https://github.com/vercel/chatbot — Next.js AI SDK and shadcn/ui application starter.
- **shadcn/ui:** https://ui.shadcn.com/ — accessible, customizable component patterns.
- **Flowise:** https://github.com/FlowiseAI/Flowise — historical visual workflow reference. Main repository archived in August 2026; avoid adopting as an active foundation without checking maintenance status.

### Inspiration synthesis
- **LegendKeeper + Obsidian:** Information architecture and campaign knowledge.
- **Foundry VTT:** Practical in-session workflow.
- **CopilotKit + assistant-ui:** Agentic interactions and modern conversational components.
- **React Flow + LangGraph Studio:** Graph visualization and execution transparency.
- **shadcn/ui + Vercel:** Clean modern visual language and implementation patterns.

## 10. Suggested implementation roadmap

### Phase 0: UX foundation
- Build a responsive design system and clickable prototypes for Campaign Dashboard, NPC detail, Session Prep, Live Console, and Agent Review.
- Use **clearly labeled fictional sample data** for two campaigns to test the information architecture.
- Establish keyboard interactions, navigation, and visual hierarchy before backend complexity.

### Phase 1: Usable campaign workspace
- Campaign CRUD and selection, entity schemas, relationships, search, notes, sessions, GM-only visibility, import/export, revision history.
- Ruleset selection with basic adapter capability registration.
- End-to-end navigation between linked entities.

### Phase 2: First useful agents
- NPC, Narrative, World/Lore, and Session Scribe agents.
- Structured proposals, preview/diff, approval, provenance, continuity checks.
- Scoped retrieval from approved campaign data.

### Phase 3: Live GM Console
- Session timeline, quick notes, pinned entities, keyboard palette, contextual AI suggestions, session recap and canon reconciliation.
- Add D&D 5e-specific encounter widgets via adapter rather than global UI assumptions.

### Phase 4: System extensibility
- Second mechanics adapter selected for the Hobbit campaign, setting packs, optional custom system schemas.
- Cross-system UI tests to ensure unsupported mechanics disappear gracefully.

### Phase 5: Advanced features
- Interactive maps, relationship graph, branching quest canvas, player-safe portal, VTT integrations, audio/transcription, multi-agent orchestration visualization.
- Treat these as optional extensions, not MVP blockers.

## 11. Acceptance criteria

1. A GM can create two campaigns with different rule systems and switch without data leakage or incompatible mechanics appearing.
2. A GM can create and link an NPC, location, faction, quest, and session from a consistent UI.
3. An agent can propose an NPC, but it is **not canon** until the GM approves it.
4. GM secrets are never exposed through player-visible screens, agent context, search results, or exports intended for players.
5. Live session mode retrieves relevant approved facts quickly and records events without auto-retconning established lore.
6. Session recap creates reviewable proposed changes and highlights contradictions.
7. Rules answers identify the applicable system and edition, cite authorized sources when available, and express uncertainty rather than inventing mechanics.
8. The interface works with keyboard navigation, readable contrast, and responsive layouts.
9. Ruleset capabilities drive UI composition; D&D-specific concepts do not leak into other systems.
10. Campaign data can be exported in an open, documented format with relationships and provenance intact.

## 12. Instructions for GitHub Copilot project space

Use this blueprint as **product intent and design guidance**, not as proof that any feature or dependency already exists in the repository.

**First:** Inspect the existing repository, architecture, package versions, UI components, agent framework, data models, and tests. Preserve functioning code and project conventions. Do not replace the stack merely because a library appears in this brief.

**Then:**
1. Produce a gap analysis between the existing app and this vision.
2. Propose a coherent UX sitemap, navigation model, and design tokens.
3. Create a screen-by-screen implementation plan, prioritizing Campaign Studio and Live GM Console.
4. Define a ruleset-agnostic campaign entity model and adapter boundary.
5. Define agent input/output contracts and the GM approval workflow.
6. Implement the smallest vertical slice: **create campaign -> create NPC via agent -> review -> approve -> link to location -> retrieve during session -> record session event**.
7. Add tests for system isolation, permissions, proposal approval, and continuity.
8. Iterate through small, reviewable changes. Document trade-offs and assumptions.

**Non-negotiables:** No automatic canon mutations; no default player access to GM secrets; no hard-coded D&D assumptions in shared components; no fictional rule citations; no copying proprietary art, rulebooks, or product UI assets.

**Immediate deliverable requested from Copilot:** A repository-aware UX/architecture proposal with prioritized issues, a clickable frontend prototype using sample campaign data, and a clear first vertical-slice implementation plan. Do not begin a broad rewrite without first presenting the plan.

---

*This document is a product concept and implementation brief. Product links are reference material; technical and licensing choices must be validated against the actual project and current upstream repositories.*
