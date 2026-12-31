# Resume the rulebook chat as the first milestone

**Module:** [MerlAIn Grimoire](../product/prd/merlain-grimoire-prd.md), which is this rulebook chat.

**Status:** Recorded on 2026-12-29 from the GM's direction (@Justrebl), updated the same day and on 2026-12-30. It is a product-direction record, not an approved PRD, and it does not change any GitHub issue. The rulebook specification it resumes is a draft awaiting review.

**Decision-maker:** @Justrebl, who is also the first user. Players come later.

## Decision

1. **The chat over the rulebook is the first milestone.** The GM resumes the rulebook-chat-first plan: the DevUI-first milestone defined in [PR #13](https://github.com/CoffeesoftDotDev/MerlAIn/pull/13) and its [MVP PRD v0.2.1](../product/prd/merlain-rulebook-mvp-prd.md).
2. **The cockpit comes after.** The Campaign Studio, the Live GM Console and the agent-assisted NPC path follow the rulebook chat. They are described in the [product blueprint](../product/RPG_GM_Assistant_Product_UX_Blueprint.md), which is product intent, not proof that anything exists.

## Added later the same day

The GM also decided, for the first milestone: one input field where the Grimoire guesses the answer form; a creature card from the book with its page beside it for « gobelin »; the cited page opening beside the conversation; a remote model may receive book excerpts; homebrew use of the GM's own copy (a declaration, not legal advice). The details and their labels are in the [handoff](../handoff.md#decided).

The GM then asked that this milestone be single-user and include an instance deployed on the local network, tested from the tablet. See the [requirements addendum](../product/prd/merlain-rulebook-mvp-requirements-addendum.md) and [ADR 0002](../planning/adrs/0002-protection-acces-comptes-locaux.md) (accepted on 2026-12-30).

## Added on 2026-12-30

The GM dropped DevUI: the milestone keeps Microsoft Agent Framework, and the agent is first tried from a console command. « DevUI-first » above names the earlier plan.

## Departure from what `main` records

This is a deliberate change of direction, not a clarification. On `main` today:

- [PR #13](https://github.com/CoffeesoftDotDev/MerlAIn/pull/13) was merged into `feat/scaffolding`, not into `main`. A snapshot of its PRD is now under `docs/product/prd/`; its README and other edits are not on `main`. This record does not merge that branch.
- When this was recorded, the [README](../../README.md) named the campaign-first slice as the first implementation milestone, and the [readiness guide](../history/implementation-readiness.md) ordered work from issue #3 to issue #11 on that basis. The README has since been aligned and the guide archived.
- The ruleset RAG plan ([PR #14](https://github.com/CoffeesoftDotDev/MerlAIn/pull/14), merged 2026-11-13; its text remains in Git history at commit `5b48467`) records in decision D2 that issues [#3](https://github.com/CoffeesoftDotDev/MerlAIn/issues/3), [#4](https://github.com/CoffeesoftDotDev/MerlAIn/issues/4) and [#5](https://github.com/CoffeesoftDotDev/MerlAIn/issues/5) come before implementing the RAG MVP, and in its confirmed direction and non-goals that no separate local prototype is created.

The GM's decision overrides that sequencing for the first milestone. A clickable prototype was built before any application code, to test the flow: see [the tablet mock design notes](../design/grimoire-tablet-mock.md). Issues #3 to #11 described the campaign-first work when this was recorded. The tracker was aligned later on 2026-12-29: the first milestone is in [Jalon 1](https://github.com/CoffeesoftDotDev/MerlAIn/milestone/1), and the campaign issues stay outside it.

## What this decision does not settle

| Item | State |
| --- | --- |
| Which book comes first | Partly answered. The GM named « The One Ring (Hobbit) »; edition, language and card fields are unconfirmed. The PRD still says the book is not identified, while the ruleset RAG plan records The One Ring 2e, third printing, with an indexing and retrieval authorization declared by the user. These records still need reconciling. |
| Whether the first book's text can be used | Partly answered. The first book is a PDF with selectable text and the GM declares homebrew use of their copy, card extraction and page display included (not legal advice). Whether a lawfully acquired digital text exists is not established. |
| Auto-link threshold versus validation before canon | Open. The GM wants links made automatically above a confidence threshold. A product blueprint asks for validation before anything enters the campaign canon. This matters for Raconter, not for the read-only rulebook chat. |
| Tablet first versus desktop Studio first | Open. The GM asked for tablet first. The blueprint puts a desktop Studio first and a tablet-friendly in-game console second. |
| Campaign notes inside rulebook answers | Answered on 2026-12-29. The prototype shows campaign notes under an answer, but the first milestone has no campaigns or campaign entities ([addendum, E12](../product/prd/merlain-rulebook-mvp-requirements-addendum.md#4-écarts-et-points-à-trancher)). |
| Model access | Partly answered. A remote model is accepted and the GM confirmed access to Azure AI Foundry. The deployment and its API behaviour are still to try. |
| Real usage | The GM has given five real questions, without pages or search times. Nothing has been tried on a real tablet or at the table. |

## Consequences

- No application code exists. The prototype is a standalone page with invented content, a simulated page and simulated matching; it validates no model accuracy.
- Product documents for the broader scope (campaigns, players, journals, exports) remain the reference for later work, not prerequisites of this milestone.
- Aligning the PRD with this direction is follow-up work for the decision-maker and is not done by this record. The README and the issue tracker were aligned on 2026-12-29.

AI assistance prepared this record from the GM's statements and from the sources linked above. The product owner must review it.
