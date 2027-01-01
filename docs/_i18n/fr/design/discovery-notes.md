---
title: Design thinking notes
description: Condensed record of the design thinking sessions with the GM, what was said, what was assumed, and what is unvalidated.
---

# Design thinking notes

**Module:** mainly [MerlAIn Grimoire](../product/prd/merlain-grimoire-prd.md); wishes about
campaigns and story-telling belong to future modules.

**Status:** Condensed on 2026-12-29 from a design thinking coaching workspace that is not
versioned. One person, the GM (@Justrebl), was interviewed and tested the mock. No player,
no other GM and no observed session. Nothing here is validated research. Quotes are kept in
French, as typed.

**Method reached:** methods 1 to 5 completed; method 6 (lo-fi prototype) in progress with the
[clickable mock](grimoire-tablet-mock.md). The method 3 synthesis was accepted with open gaps.

## Problem and vision

- **Problem (assumed, single source):** preparing or at the table, the GM needs to get from an
  intention to the exact rule, in French or English books, and check it against the source.
  GM's words: « It is still difficult to exactly find a passage or a rule spec. or help with
  interpreting it ».
- **How might we:** take a GM from a vague intention to the right passage without knowing the
  book's wording; make clear what the book says, what is interpretation and what is left to the
  GM; let the GM verify an answer quickly at the table.
- **Vision:** a companion that takes a game master from a question to the exact rule, lets them
  check it against the source page, and keeps what the book says apart from interpretation.
- **Persona:** the GM, who uses a bound paper rulebook, holds it in French and English, is the
  first user and the decision maker. Experience level, place of play and network are unknown.

## Questions the GM asked

First round (imagined, not observed): « Quelle est la séquence de combat ? », « Est-ce que je
peux discuter autant que je veux avec un marchand ? », « Qui tranche en cas de conflit entre un
joueur et un NPC? », « Combat ? » (give the sequence or refine through several turns).

Later round, context « A chaque fois que j'ai un doute sur un point précis de règle ». No page,
time or friction was measured. The expected answer shape is the coach's reading.

| Question | Expected shape |
| --- | --- |
| « J'ai besoin de retrouver les caractéristiques d'un gobelin » | The full card or table from the book, with its page |
| « combien de points je peux mettre dans telle caractéristique et quelles sont les conditions » | A numeric rule and its conditions |
| « a quel moment je peux donner un niveau aux joueurs » | A conditional rule |
| « comment est calculé le décompte des dégats » | A procedure in steps |
| « a-t-on un maximum d'actions dans une journée? » | Yes or no with the limit, or « le livre ne le dit pas » |

## Constraints and wishes

- Books as text PDF or scanned PDF, both valid; French and English; used in preparation and at
  the table; tablet at the table; first book is a PDF with selectable text.
- Game named later: « The One Ring (Hobbit) ». Edition, language and card fields unconfirmed.
- Rights, declared by the GM, not legal advice: « Oui oui tu peux le faire, il s'agira de
  toutes façons d'une solution homebrew » (card extraction and page display for the GM's own
  copy). Guard-rail: no book content in the public repository.
- Remote model for book excerpts accepted: « Oui, un modèle distant me convient ».
- Wished: read the book like a PDF reader with full-text search, occurrence by occurrence;
  hybrid question answering; a consolidated answer or the full sections; a page preview beside
  the conversation; voice; entity cards; a connected entity graph; a conditional tree.

## Ideas, themes and concepts

Thirty-one ideas from the GM (one added during the concept review), grouped into five themes,
all kept by the GM:

| Theme | Belief | Needs |
| --- | --- | --- |
| A. The book has the last word | Trust comes from seeing the source (PDF reader, Q&A, sections, page view) | Rulebook only |
| B. The campaign remembers | The assistant should know where we are (past events, goals, where the last session stopped, search over enriched content) | Campaign history |
| C. The world is something you handle | Seeing and linking entities beats reading lists (cards by category, node graph, session « deck ») | Entities and links |
| D. A co-creator with limits | Invention is welcome inside the campaign's rules (maps, moodboard, NPCs, creatures) | Art direction, generation |
| E. Stay in the game | Asking should not interrupt play (live research view, voice) | Cross-cutting |

| Concept | GM's silent review | Note |
| --- | --- | --- |
| The Open Rulebook (page beside the answer) | Rework, yet the one to take to the next game | Chosen to prototype first |
| Campaign Web (linked cards, session deck) | Strong | Needs campaign data that does not exist |
| Living Bestiary (browse and create creatures with the agent) | Rated strong after being added | Needs structured creature data; generated statistics need checking |
| Tree of Possibles (branches from where the story stopped) | Rework | Needs campaign history and generation |

Tension noted: the concept that resonates most (Campaign Web) is not the one wanted first.

## First milestone as framed in the sessions

Rulebook chat first, the DevUI-first milestone of [the rulebook PRD](../product/prd/merlain-rulebook-mvp-prd.md):
chat through an agent framework to Microsoft Foundry (Responses API, application credentials),
local read-only MCP search over a small synthetic Markdown corpus and operator-supplied excerpts
never committed, an answer with a section reference or a statement that evidence is missing,
conversations kept in PostgreSQL through Compose and resumable after restart, DevUI on loopback
only. Added by the GM: quoted passage first, then a clearly labelled interpretation. DevUI was
dropped on 2026-12-30.

Changed during the concept review: the first usable version shows the source page beside the
answer. This pulls PDF import with page numbers forward and likely needs a dedicated screen.
Ctrl+F search and clickable sections were not in that version. A build session started on the
text-only milestone, was paused and removed; it wrote no code.

## Campaign authoring in natural language

Opened on 2026-12-29 as a separate sub-scope:

> « J'aimerais aussi ton aide pour design-thinking deep diver sur la confection d'une campagne en
> langage naturel : j'aimerais notamment que le graph des noeuds d'entité se construise à la volée
> selon ce que je décris dans ma campagne (je vais au "marché aux fleurs" et j'y rencontre "Louise
> la marchande" => me propose les entités qui semblent exister comme "marché des fleurs épanouies"
> et "Louise la vendeuse de fleurs" qui sont les entités canoniques, avec un indice de confiance par
> modèle de décision) »

GM answers: used in preparation and post-session recap, not live play; above a confidence
threshold link automatically, otherwise ask; resolve descriptions, not only names (« le joueur
qui joue un nain » should offer « Gimli », imagined, no real case yet); flag an undescribed story
branch without inventing or suggesting what follows (« Parfait ! »); two separate modes,
« préparation » (Raconter, graph, entity card) and « Assistance in-game » (chat, graph, card).

Test scene, the GM's own invented text:

> « Je veux que mon groupe se rapproche du marché aux fleurs, dans lequel ils croiseront la
> marchande qui leur proposera une quête de livraison des joncquilles. Ces joncquilles leur
> permettront de réaliser des recettes d'alchimie s'ils décident de les garder. Ils rencontreront
> le bourg-mestre en cours de route qui leur demandera de remettre les joncquilles qui sont
> interdites à la vente en raison de cas étranges de maladie au village. L'enquête sur ces maladie
> enclenche une branche qui peut emmener les aventuriers dans le repaire de la liche s'ils décident
> de s'y aventurer »

The matcher was simulated by hand (« Wizard of Oz »); existing sheets were assumed. The scene
holds two structures: an entity graph and a conditional tree (keep the flowers; meet the mayor;
investigate, then enter the lair). One branch is open: what happens if the group hands the
flowers to the mayor. This is one scene, not a measure of model accuracy. Coach proposals still
to test: automatic links visible and undoable; doubts gathered at the end of the story.

## Mock test rounds

All self-reported, not observed: no device, place or timing recorded.

1. Page beside the answer: « Aucune hésitation ». An independent review found defects in that
   version. Inconclusive.
2. Entity links in text: « Les liens sont oks et fonctionnels », plus the request for a typed,
   coloured graph and a navigation trail.
3. Single field: « J'aimerais que la page du livre s'ouvre à droite si le chat propose une page
   du livre comme référence ». Not observed: whether each guessed answer shape matched what the
   GM expected.

## Unvalidated assumptions and next evidence

| Assumption | How to check |
| --- | --- |
| Foundry works with Responses, tool calling and application credentials | First build run |
| Local retrieval can match French questions to English passages | Cross-language test questions |
| Real questions resemble the examples | Collect 5 to 10 real questions with their page and the time they took on paper: exact wording, paraphrase, two sections, absent from the book, vague |
| PDF headings are recoverable | Inspect at import, without committing anything |
| A page beside the answer lets the GM check a rule in about 20 seconds | Real tablet, real session; the target itself is not confirmed |

The method 3 problem statement is not validated until the real questions are collected
(GM's choice, 2026-12-29).

Prepared with AI assistance from the GM's statements. The product owner must review it.
