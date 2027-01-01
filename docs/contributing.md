---
title: Contributing
description: Where to help, how to make a change, project principles and licence.
---

# Contributing

MerlAIn is a side project, built to be usable by anyone on their own machine. Bug reports, fixes,
documentation and ideas are welcome.

It is modular: [MerlAIn Core](core/index.md) is the mandatory base, and
[MerlAIn Grimoire](grimoire/index.md), the rulebook module, is the only feature module so far.
Say which one your issue or pull request concerns.

## Where to help

- Browse the [open issues](https://github.com/CoffeesoftDotDev/MerlAIn/issues). Comment on one
  before starting a larger change, so work isn't duplicated.
- Report a bug with the steps, what you expected, and the relevant log lines. Remove secrets,
  book content and personal data first.
- Try MerlAIn with your own books and tell us where retrieval or OCR disappoints, describing the
  layout rather than quoting the text.

## Making a change

1. Fork the repository and create a branch from `main`.
2. Set up your [development environment](development.md).
3. Keep the change focused and add a test when behaviour changes.
4. Run the [checks](development.md#tests-and-checks), and update the documentation the change
   affects, in [English and French](development.md#languages).
5. Open a pull request that says what changes, why, and how you verified it. When it touches the
   documentation, an [automated review](development.md#documentation-workflows) comments on it
   where it is configured.

## Tests and isolation

API tests use a temporary SQLite database and in-memory fakes, so they need no service and never
touch your data. The OCR test is skipped without Tesseract, and the S3 contract tests run only when
their environment variables are set. Web tests run with Vitest and `web/tests/contract.test.ts`
checks that the interface only calls routes of the API contract. See
[Development](development.md#tests-and-checks) for the commands.

## Architecture

| Path | Module | Responsibility |
| --- | --- | --- |
| `src/MerlAIn.Api/Auth/`, `Data/`, `Telemetry/` | Core | Local account and sessions, EF Core model and migrations, OpenTelemetry export |
| `src/MerlAIn.Api/Books/`, `Search/` | Grimoire | Import, OCR and chunking; Meilisearch search, and the search service that calls it for the API and the import worker |
| `src/MerlAIn.Api/Agent/`, `Answers/` | Grimoire | The rules agent, conversations and answer assembly |
| `web/src/` | Both | Sign-in and layout (Core); library, import log, chat and PDF viewer (Grimoire) |
| `contracts/` | Both | Versioned contracts: the public API (`openapi/`) and the one between the services (`internal/`) |

Core and Grimoire are a product boundary, not a code boundary: they run in one process and
`Program.cs` wires both. Read the [Core](core/architecture.md) and
[Grimoire](grimoire/architecture.md) architecture pages before changing either.

## Continuous integration

`ci.yml` runs on every push and pull request. The `api` job builds and tests the API in Release
mode; the `web` job runs `npm ci`, the tests, the linter and the build. `pages.yml` builds this
site in English and French with warnings as errors and publishes it from `main`; see
[Development](development.md#documentation-workflows).

## Principles

- **Self-hostable:** defaults run locally; external services stay optional and replaceable.
- **Proportionate:** this is a homebrew application, not an enterprise platform. Prefer the simple
  solution.
- **Grounded:** answers quote the book; nothing is presented as a rule without a passage.
- **Private:** conversations are not persisted (as built;
  [ADR 0012](planning/adrs/0012-conversations-conservees-30-jours-chiffrees.md), accepted, will keep
  them 30 days, encrypted per user), and content capture stays opt-in.
- **Accessible:** interface changes target WCAG 2.2 AA (keyboard, contrast, labels).

## Licence

Contributions are released under the
[MIT licence](../LICENSE). Never add rulebooks or other game content to the repository.
