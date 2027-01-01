---
applyTo: 'docs/**'
description: 'MerlAIn documentation site rules: modules, navigation, page anatomy and project records. Read before editing or reviewing docs; they override the dev-docs-site skill model.'
---

# MerlAIn documentation rules

## Modules

The split is a product boundary, not a code boundary: flag any claim of a module system in the
code.

- MerlAIn Core, mandatory: sign-in, web application, HTTP API, storage, deployment,
  configuration, diagnostics.
- MerlAIn Grimoire: rulebooks (import, search, questions, conversations).

## Navigation

- Captioned toctrees: Guides, MerlAIn Core, MerlAIn Grimoire, Developers, Project.
- Module-specific pages (workflows included) go under their module; Guides is cross-module only.
- Records and architecture are separate per module (`core/records.md`, `grimoire/records.md`,
  `records.md`).
- A new ADR has a `module-core` or `module-grimoire` tag, a **Module** line under its title, and
  an entry in that module's records.

## Pages

- Source is `docs/`. Public pages are in English.
- The home page has a wide banner and lists the two modules. No feature cards there: they are on
  the module overview pages.
- `troubleshooting.md` groups symptoms by module (`##` module, `###` symptom).
- Guide and module pages keep a `#` heading in addition to the frontmatter title.
- `api-reference.html` renders `contracts/openapi/merlain-api-v1.json` and is linked from `api.md`.

## Project records

Records are `docs/planning/`, `docs/product/`, `docs/design/`, `docs/decisions/`, `docs/history/`,
`docs/architecture/first-campaign/`, `docs/handoff.md` and `docs/api/`.

- They are kept as written, often in French, and included in the site on purpose.
- Review them only when a change touches them, and only for broken links, secrets,
  contradictions with accepted ADRs and a wrong module label.
