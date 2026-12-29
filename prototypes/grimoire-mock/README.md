# Grimoire mock

A clickable, single-file prototype of "Le Grimoire ouvert", a rulebook assistant for a tabletop RPG game master. The content is invented, the rulebook page is simulated, and no model or service is called. This folder holds no application code.

- `grimoire-maquette.html`: the page (version P20). Open it in a browser; it needs no network.
- `verify/`: Node.js 22 or later checks that drive the page in headless Microsoft Edge. They need no installed package.
- `screenshots/`: captures produced by `verify/verify-modes.js`.

Design decisions, open points and how to run the checks are in [the design notes](../../docs/design/grimoire-tablet-mock.md). Next steps are in [the handoff](../../docs/handoff.md).
