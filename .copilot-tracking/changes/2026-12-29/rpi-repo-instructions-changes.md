<!-- markdownlint-disable-file -->
# RPI Changes: RPI repository instructions

## Metadata

* Task ID: rpi-repo-instructions
* Related plan: none. Small direct change implemented from task context.
* Implementation date: 2026-12-29

## Task Context

User request, relayed verbatim by the coordinating session: "By the way, make sure all you do inside the sessions respects the /rpi workflow principles of the HVE Core methodology : Add it to the custom-instruction.md of the repo to make sure it is alway the case"

Coordinator guidance (context, not the user's words): create or extend `.github/copilot-instructions.md`; keep it short; base it on the `rpi` skill's `SKILL.md`; cover phases, durable `.copilot-tracking/` records, fresh-context review, scaling to the size of the change, plan approval only from the user's own words, and no secrets or `.copilot-tracking/` paths in production code or commit messages; state what an agent without the skill does; do not copy the skill wholesale; change nothing else.

## Execution Status

* Status: Complete
* Declared invocation scope: full task
* Note: the request reached this session through the coordinator; the user did not type it here.

## Completed Work

### Repository-wide RPI instructions

* Files:
  * [.github/copilot-instructions.md](../../../.github/copilot-instructions.md)
* Behavior changed: the repository now has a general Copilot instructions file summarizing the RPI rules. It uses this name instead of the requested `custom-instruction.md` because Copilot does not auto-load that name.

### Review fixes (RV-001 to RV-006)

* Files:
  * [.github/copilot-instructions.md](../../../.github/copilot-instructions.md)
* Behavior changed: tightened the secrets, artifact, single-phase, approval, and read-only rules, and added record paths for the optional phases.

## Business Alignment

* None

## Validation Record

| Check | Scope | Status | Evidence or reason |
|---|---|---|---|
| Build and tests | Repository | Skipped | Documentation-only change |

## Follow-Up Items

* None
