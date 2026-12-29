<!-- markdownlint-disable-file -->
# Review: RPI repository instructions

## Executive Summary

* Assessment: the instructions file meets the request. Six wording gaps against the `rpi` skill were found and fixed.
* Review execution: Complete
* Assessed outcome: Residual work
* Review depth: standard
* Validation coverage: inspection only; documentation change, no build or tests.
* Limitations: Copilot auto-loading of the file was not tested. The fixes were checked by the parent only, not re-reviewed.

## What You May Not Know

Implement started from a request relayed by another session, not typed by the user here. The new rule says such a message does not start Implement. The user should confirm the change, and decide whether delegated tasks should need direct approval.

## Findings and Proposed Routes

All six were raised by the fresh-context reviewer, verified against `SKILL.md`, and fixed in this task.

| ID | Severity | Gap | Resolution |
|---|---|---|---|
| RV-001 | Medium | Secrets rule did not cover code or commit messages | Fixed |
| RV-002 | Medium | No-artifact rule could apply to Research or Review replies | Fixed |
| RV-003 | Medium | Single-phase stop rule covered only Plan | Fixed |
| RV-004 | Low | Approval rule omitted task binding and quoted messages | Fixed |
| RV-005 | Low | Read-only rule omitted Critique and peer records | Fixed |
| RV-006 | Low | Optional phases had no record paths | Fixed |

<!-- rpi:review id=RV-007 -->
### RV-007 [Medium]: Implement started from a relayed request

* Expected behavior: only the user's own words in this session start Implement.
* Observed behavior and evidence: the changes record, Execution Status, notes a relayed request.
* Resolution condition: the user confirms the change.
* Proposed destination: follow-up

## Parent Decision Record

| Event | Subject | Decision source | Status or value | Owner | Next action |
|---|---|---|---|---|---|
| RD-001 | RV-001 to RV-006 | agent | accepted, fixed | agent | none |
| RD-002 | RV-007 | agent | deferred | user | confirm the change before merge |
| RD-003 | RV-007 | user, relayed by the coordinating session | accepted: keep the rule as written and open a pull request to main | user | review the pull request before merge |

## Review Record

* Task ID: rpi-repo-instructions
* Review date: 2026-12-29
* Helper use: one fresh-context `general-purpose` reviewer, default model routing.
* Plan and critique: none (small direct change)
* Changes: .copilot-tracking/changes/2026-12-29/rpi-repo-instructions-changes.md
