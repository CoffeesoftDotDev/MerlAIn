---
applyTo: 'docs/**'
description: 'Intentional deviations of the MerlAIn documentation site from the dev-docs-site model.'
---

# MerlAIn documentation site

Read the "Conventions" of `docs/development.md` (modules, ADRs, API reference) and the captioned
toctrees of `docs/index.md` first. These deviations from the site model are intentional: do not
report or "fix" them.

- Module-specific pages, workflows included, go under their module's section; Guides is for
  cross-module pages.
- The home page has a banner and the module cards, not feature cards. Pages keep a `#` heading next
  to the frontmatter title.
- The records indexed by `records.md`, `core/records.md` and `grimoire/records.md` are kept as
  written, often in French, and belong to the site on purpose. Review them only when a change
  touches them, and only for broken links, secrets, contradictions with accepted ADRs and a wrong
  module label.
