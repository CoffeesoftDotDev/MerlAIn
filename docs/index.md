---
title: MerlAIn
description: Self-hostable, modular assistant for tabletop role-playing, starting with your rulebooks.
---

# MerlAIn

```{image} _static/banner.jpg
:alt: MerlAIn banner, an old wizard reading a glowing rulebook. Ask, search, cite, play.
:width: 100%
```

MerlAIn is a self-hostable, modular assistant for tabletop role-playing. It runs on your machine
with Docker or Podman and grows module by module. Today it answers rules questions from your own
rulebooks, with the cited page open beside the conversation; the chat model is optional and
configurable.

These pages are for people who run MerlAIn, extend it, or want to contribute.

## Modules

::::{grid} 1 1 2 2
:gutter: 3

:::{grid-item-card} 🧱 MerlAIn Core (mandatory)
:link: core/index
:link-type: doc

Sign-in, web application, HTTP API, storage, deployment and diagnostics.
:::

:::{grid-item-card} 📖 MerlAIn Grimoire
:link: grimoire/index
:link-type: doc

Import your rulebooks, ask, and get answers quoted from the page.
:::
::::

## Where to start

::::{grid} 1 2 3 3
:gutter: 3

:::{grid-item-card} 🚀 Getting started
:link: getting-started
:link-type: doc

Run the stack, create your account and import a first book.
:::

:::{grid-item-card} 🔄 Workflows
:link: workflows
:link-type: doc

Import a rulebook, ask a question, search your books.
:::

:::{grid-item-card} ⚙️ Configuration
:link: configuration
:link-type: doc

Environment variables, the remote model, storage and reverse proxy.
:::

:::{grid-item-card} 🔭 Observability
:link: observability
:link-type: doc

Traces, metrics and logs, and what they contain.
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

## What MerlAIn does

::::{grid} 1 2 3 3
:gutter: 3

:::{grid-item-card} Import your rulebooks
Upload a PDF; pages are read from the text layer or by local OCR.
:::

:::{grid-item-card} Answer from the page
Get an answer with a quote from the book and the page it comes from.
:::

:::{grid-item-card} Search without a model
Keyword, semantic or hybrid search returns cited passages on its own.
:::

:::{grid-item-card} Run it yourself
Start the stack with Docker or Podman; only the app is published, on loopback.
:::

:::{grid-item-card} Connect other clients
Every feature is an HTTP API operation, described by an OpenAPI contract.
:::

:::{grid-item-card} Follow what happens
Export traces, metrics and logs to an optional dashboard.
:::
::::

## Check the page behind every answer

Answers can be wrong. Each one cites its passage: select the citation to open the PDF page beside
the conversation, and trust the page over the interpretation.

```{toctree}
:hidden:
:caption: Guides

getting-started
workflows
configuration
observability
troubleshooting
```

```{toctree}
:hidden:
:caption: MerlAIn Core

Core overview <core/index>
core/architecture
core/records
```

```{toctree}
:hidden:
:caption: MerlAIn Grimoire

Grimoire overview <grimoire/index>
grimoire/architecture
grimoire/records
```

```{toctree}
:hidden:
:caption: Developers

development
api
contributing
```

```{toctree}
:hidden:
:caption: Project

records
```
