---
title: MerlAIn Grimoire
description: The rulebook module. Import your PDFs, search them and get answers quoted from the page.
---

# MerlAIn Grimoire

MerlAIn Grimoire is the rulebook module, built on [MerlAIn Core](../core/index.md). You import your
own PDF rulebooks, ask a rules question and get an answer quoted from the book, with the cited page
open beside the conversation. It is the only feature module so far.

## What it does

::::{grid} 1 1 2 2
:gutter: 3

:::{grid-item-card} Answers from your books
An answer shows the passage it relies on, its book and its page. Quotes come from the retrieved
text, never from the model.
:::

:::{grid-item-card} Works without a model
With no model configured, or when it fails, Grimoire still shows the matching passages and the PDF.
:::

:::{grid-item-card} Local OCR
Scanned pages are read on your machine with Tesseract (French and English).
:::

:::{grid-item-card} Conversations are not saved
They stay in server memory and disappear at sign-out, session expiry or restart. A configured
remote model still receives your questions and the retrieved passages.
:::
::::

## Using it

1. In the library, import a PDF (500 MB at most), then confirm its title, game, edition and
   language.
2. Follow the import in **Journal des imports**.
3. Ask your question in the chat, and select a citation to open the page.

[Getting started](../getting-started.md#import-a-first-book) walks through these steps.

## Current limits

- A question searches every imported book; you can't choose which ones.
- Books can't be deleted or replaced yet.
- French and English books only.
- After an interrupted import or a forced-OCR retry, a book may need
  [re-indexing](../troubleshooting.md#a-page-is-missing-from-search-or-old-text-is-still-quoted).
- Not yet checked on a real tablet, over the local network or with a scanned rulebook; see the
  [Jalon 1 milestone](https://github.com/CoffeesoftDotDev/MerlAIn/milestone/1).

Answers can be wrong: check the cited page.

## Go further

- Set up the model, OCR and search in [Configuration](../configuration.md).
- Write a client with the [HTTP API](../api.md).
- Understand it with [Grimoire architecture](architecture.md).
- Read its requirements, decisions and design notes in [Grimoire records](records.md).
