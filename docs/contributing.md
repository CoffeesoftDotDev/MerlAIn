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
   affects.
5. Open a pull request that says what changes, why, and how you verified it. When it touches the
   documentation, an [automated review](development.md#documentation-workflows) comments on it
   where it is configured.

## Principles

- **Self-hostable:** defaults run locally; external services stay optional and replaceable.
- **Proportionate:** this is a homebrew application, not an enterprise platform. Prefer the simple
  solution.
- **Grounded:** answers quote the book; nothing is presented as a rule without a passage.
- **Private:** conversations are not persisted, and content capture stays opt-in.
- **Accessible:** interface changes target WCAG 2.2 AA (keyboard, contrast, labels).

## Licence

Contributions are released under the
[MIT licence](../LICENSE). Never add rulebooks or other game content to the repository.
