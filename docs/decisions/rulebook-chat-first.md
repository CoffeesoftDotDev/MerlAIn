# Resume the rulebook chat as the first milestone

**Status:** Recorded on 2026-12-29 from the GM's direction (@Justrebl). It is a product-direction record, not an approved PRD, and it does not change any GitHub issue. The rulebook specification it resumes is a draft awaiting review.

**Decision-maker:** @Justrebl, who is also the first user. Players come later.

## Decision

1. **The chat over the rulebook is the first milestone.** The GM resumes the rulebook-chat-first plan: the DevUI-first milestone defined in [PR #13](https://github.com/CoffeesoftDotDev/MerlAIn/pull/13) and its [MVP PRD v0.2.1](https://github.com/CoffeesoftDotDev/MerlAIn/blob/95e810ca4dfa1cb966d15051950fa07f195568c0/.copilot-tracking/squad/members/produit/prd/2026-11-12/merlain-rulebook-mvp-prd.md).
2. **The cockpit comes after.** The Campaign Studio, the Live GM Console and the agent-assisted NPC path follow the rulebook chat. These names come from a product blueprint that is not in this repository, so their content is not described here.

## Departure from what `main` records

This is a deliberate change of direction, not a clarification. On `main` today:

- [PR #13](https://github.com/CoffeesoftDotDev/MerlAIn/pull/13) was merged into `feat/scaffolding`, not into `main`. Its PRD and its README are not on `main`. This record does not merge that branch.
- The [README](../../README.md) still names the campaign-first slice as the first implementation milestone, and [implementation readiness](../implementation-readiness.md) orders work from issue #3 to issue #11 on that basis.
- The ruleset RAG plan ([PR #14](https://github.com/CoffeesoftDotDev/MerlAIn/pull/14), merged 2026-11-13; [plan text](https://github.com/CoffeesoftDotDev/MerlAIn/blob/5b48467548c64ac9496256c0c84b6b00b0e2daa3/.copilot-tracking/plans/2026-11-12/ruleset-rag-mvp-plan.md)) records in decision D2 that issues [#3](https://github.com/CoffeesoftDotDev/MerlAIn/issues/3), [#4](https://github.com/CoffeesoftDotDev/MerlAIn/issues/4) and [#5](https://github.com/CoffeesoftDotDev/MerlAIn/issues/5) come before implementing the RAG MVP, and in its confirmed direction and non-goals that no separate local prototype is created.

The GM's decision overrides that sequencing for the first milestone. A clickable prototype was built before any application code, to test the flow: see [the tablet mock design notes](../design/grimoire-tablet-mock.md). Issues #3 to #11 have not been reconciled with this direction and still describe the campaign-first work.

## What this decision does not settle

| Item | State |
| --- | --- |
| Which book comes first | Open. The PRD says the title, edition, language and PDF are not identified and must not be assumed to be The One Ring 2e. The ruleset RAG plan records The One Ring 2e, third printing, with an indexing and retrieval authorization declared by the user. These two records contradict each other. |
| Whether the first book's text can be used | Open. The first book is a PDF with selectable text, but whether a lawfully acquired digital text exists is not established. |
| Auto-link threshold versus validation before canon | Open. The GM wants links made automatically above a confidence threshold. A product blueprint asks for validation before anything enters the campaign canon. This matters for Raconter, not for the read-only rulebook chat. |
| Tablet first versus desktop Studio first | Open. The GM asked for tablet first. The blueprint puts a desktop Studio first and a tablet-friendly in-game console second. |
| Campaign notes inside rulebook answers | Open. The prototype shows campaign notes under an answer. Whether the first milestone includes them is not decided. |
| Model access | Open. Access to the configured Microsoft Foundry endpoint is unconfirmed. |
| Real usage | None. No real rulebook question has been collected, and nothing has been tried on a real tablet or at the table. |

## Consequences

- No application code exists. The prototype is a standalone page with invented content, a simulated page and simulated matching; it validates no model accuracy.
- Product documents for the broader scope (campaigns, players, journals, exports) remain the reference for later work, not prerequisites of this milestone.
- Aligning the issue tracker, the PRD and the README with this direction is follow-up work for the decision-maker and is not done by this record.

AI assistance prepared this record from the GM's statements and from the sources linked above. The product owner must review it.
