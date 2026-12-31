---
title: MerlAIn
description: Self-hostable assistant for tabletop rulebooks, with quoted answers and the cited page.
---

# MerlAIn

```{image} _static/banner.jpg
:alt: MerlAIn banner, an old wizard reading a glowing rulebook. Ask, search, cite, play.
:width: 100%
```

MerlAIn is a self-hostable assistant for tabletop rulebooks. You import your own PDFs, ask a rules
question from a tablet, and get an answer quoted from the book, with the cited page open beside the
conversation. It runs on your machine with Docker or Podman; the chat model is optional and
configurable.

These pages are for people who run MerlAIn, extend it, or want to contribute.

## Where to start

::::{grid} 1 2 3 3
:gutter: 3

:::{grid-item-card} 🚀 Getting started
:link: getting-started
:link-type: doc

Run the stack, create your account and import a first book.
:::

:::{grid-item-card} ⚙️ Configuration
:link: configuration
:link-type: doc

Environment variables, the remote model, storage and reverse proxy.
:::

:::{grid-item-card} 🏗️ Architecture
:link: architecture
:link-type: doc

How import, search and the Grimoire agent fit together.
:::

:::{grid-item-card} 🛠️ Development
:link: development
:link-type: doc

Local setup, tests, the API contract and these docs.
:::

:::{grid-item-card} 🔌 HTTP API
:link: api
:link-type: doc

Write a CLI, a script or another client.
:::

:::{grid-item-card} 🤝 Contributing
:link: contributing
:link-type: doc

Pick an issue and open a pull request.
:::
::::

## What it does

::::{grid} 1 1 2 2
:gutter: 3

:::{grid-item-card} Answers from your books
An answer shows the passage it relies on, its book and its page. Quotes come from the retrieved
text, never from the model.
:::

:::{grid-item-card} Works without a model
With no model configured, or when it fails, MerlAIn still shows the matching passages and the PDF.
:::

:::{grid-item-card} Local OCR
Scanned pages are read on your machine with Tesseract (French and English).
:::

:::{grid-item-card} Conversations are not saved
They stay in server memory and disappear at sign-out, session expiry or restart. A configured
remote model still receives your questions.
:::
::::

```{toctree}
:hidden:
:caption: Guides

getting-started
configuration
observability
troubleshooting
```

```{toctree}
:hidden:
:caption: Developers

architecture
development
api
contributing
```

```{toctree}
:hidden:
:caption: Records

records
```
