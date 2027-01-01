---
title: Workflows
description: Choose and understand the three ways to work with your books - import, ask and search - and what each one returns.
---

# Workflows

MerlAIn has three workflows, all part of [MerlAIn Grimoire](grimoire/index.md) and all available in the
[HTTP API](api.md). Pick the one that matches your goal.

| Your goal | Action | Workflow |
| --- | --- | --- |
| Add a rulebook, or fix one that did not import well | Upload a PDF, then retry, force OCR or re-index | [Import a rulebook](#import-a-rulebook) |
| Get an answer with the page it comes from | Ask a question in a conversation | [Ask a rules question](#ask-a-rules-question) |
| Get the matching passages, with no model involved | Send a search | [Search your books](#search-your-books) |

:::{important}
Every workflow needs a signed-in session. Only import books you are allowed to use: MerlAIn's
licence does not cover game content. Answers can be wrong, so check the cited page.
:::

## Import a rulebook

Upload a PDF, confirm its details and follow the import. Reading the pages, including OCR, runs in the
background, so the upload returns at once.

:::{figure} assets/import-workflow.svg
:alt: Import workflow. You upload a PDF. The API rejects unreadable, protected, empty, oversized or already imported files. Otherwise the import runs in the background while you confirm the book details. It ends Ready, Partial or Failed, and a Partial or Failed book can be retried, force-OCRed or re-indexed.
:width: 100%

From the upload to a searchable book.
:::

### Options along the path

| Stage | What happens | Related options |
| --- | --- | --- |
| Upload | The PDF is checked, hashed and stored; the book is queued. The title and language are guessed | `POST /api/v1/books` with the `file` form field; optional `forceOcr=true` |
| Rejection | Nothing is stored. An unreadable PDF, a PDF with no page or protected by a password gives `422`; a file over the limit `413`; a file already imported `409`, with the existing book | `Import__MaxFileMegabytes` (500 by default) |
| Import | Each page is read from its text layer, or by OCR when it carries an image and little or no text. Each page is saved, then its passages are indexed | `Import__OcrLanguages`, `Import__OcrDpi`, `Import__PageTimeoutSeconds` |
| Details | You confirm the title, game, edition and language (`fr` or `en`) | `POST /api/v1/books/{id}/metadata` |
| Result | The book is `Ready` (every page read), `Partial` (some pages failed) or `Failed` (no page, no text, or the import crashed and must be restarted) | `GET /api/v1/books/{id}` and `GET /api/v1/books/{id}/logs` |
| Fix | Retry the failed pages, force OCR on every page, or rebuild the index from the saved text | `POST /api/v1/books/{id}/retry`, `POST /api/v1/books/{id}/reindex` |

In the interface (in French), use **+** in the library (**Bibliothèque**), then **Importer** and
**Confirmer les informations**. The **Journal des imports** button shows each book's log. Use
**Réessayer les pages en échec**, or **Forcer l'OCR sur toutes les pages** under the book's
**Détails**. When indexing failed, the book shows the error and **Réessayer l'indexation**. See
[Getting started](getting-started.md#import-a-first-book) for the full walk-through.

```sh
# Upload, with OCR forced on every page (after signing in, see the HTTP API page)
curl -b cookies.txt -F file=@rulebook.pdf -F forceOcr=true http://localhost:5080/api/v1/books

# Follow the import, then retry the failed pages
curl -b cookies.txt http://localhost:5080/api/v1/books/<id>/logs
curl -b cookies.txt -H 'Content-Type: application/json' -d '{"forceOcr":false}' \
  http://localhost:5080/api/v1/books/<id>/retry
```

Things to know:

- A retry or a re-index is refused with `409` while the book is still importing. A re-index answers
  `503` when the search engine could not be updated, and an upload answers `503` when object storage
  is unavailable.
- Forced OCR replaces a page's text with the OCR text. A page keeps its previous text until it has
  been read again, and keeps it if the new read brings nothing.
- The same file can't be imported twice, and books can't be deleted yet.

## Ask a rules question

Ask in a conversation and get an answer that quotes the book, with its page. Conversations are kept
30 days after their last exchange, encrypted per account: you find them again after signing out or
on another device.

:::{figure} assets/ask-workflow.svg
:alt: Ask workflow. You send a question. Without a chat model, MerlAIn searches the books directly. With a model, the agent searches the books and picks passages. The result is an answer, passages only with a notice, or no reliable answer.
:width: 100%

From the question to one of three outcomes.
:::

### Options along the path

| Stage | What happens | Related options |
| --- | --- | --- |
| Conversation | A conversation is created and kept 30 days after its last exchange | `POST /api/v1/threads`, then `GET /api/v1/threads` and `GET /api/v1/threads/{id}` |
| Question | The question must have 1 to 2000 characters | `POST /api/v1/threads/{id}/messages` with `{"text": "..."}` |
| Without a model | Up to 8 passages from a direct hybrid search, with a notice | The model counts as configured only with an endpoint, a name and an API key or an application registration (`MODEL_*`) |
| Agent turn | The model calls the search tool (1 to 4 queries per round, 4 rounds at most), picks passages and gives a quote from them | `MODEL_*` variables, `Model__TurnTimeoutSeconds` (120 by default) |
| Result | `answered`, `passages` or `no_reliable_answer` in the `status` of the reply | A notice says why when passages are shown alone |

```sh
# Create a conversation, then ask (use the id that the first call returns)
curl -b cookies.txt -X POST http://localhost:5080/api/v1/threads
curl -b cookies.txt -H 'Content-Type: application/json' \
  -d '{"text":"How does initiative work?"}' \
  http://localhost:5080/api/v1/threads/<id>/messages
```

Things to know:

- **Answered**: the form (when the answer has one), the quote, the interpretation and the citations.
  The quote must match a retrieved passage: it is never free model text.
- **Passages only**: there is no model, the model failed or timed out while passages were already
  found, or it picked no passage. The notice above the passages says which.
- **No reliable answer**: nothing relevant was found, the model could not support an answer, or the
  search engine is unavailable.
- A configured model receives your question, the retrieved passages, your last three exchanges and
  the books' languages.

## Search your books

Search every imported book and get cited passages, without a model. A CLI or a script can use it to
check what MerlAIn finds for a question.

:::{figure} assets/search-workflow.svg
:alt: Search workflow. You send a query with a mode and a limit. The API returns ranked passages with their book, page and heading.
:width: 100%

From the query to the ranked passages.
:::

### Options along the path

| Stage | What happens | Related options |
| --- | --- | --- |
| Query | You send the text to search | `POST /api/v1/search` with `q` |
| Options | Keyword, semantic or hybrid search; how many passages to return; how much semantic ranking weighs | `mode` (hybrid by default), `limit` (1 to 20, 6 by default), `semanticRatio` (0 to 1, hybrid only) |
| Result | Ranked passages with their book, page and heading. Passages ranked below the threshold are ignored | `Search__MinScore` (0.3 by default), `Search__SemanticRatio` (0.5 by default) |

```sh
curl -b cookies.txt -H 'Content-Type: application/json' \
  -d '{"q":"How does initiative work?","mode":"keyword","limit":3}' \
  http://localhost:5080/api/v1/search
```

Things to know:

- The query is searched as written, in the language you wrote it. The agent of the
  [ask workflow](#ask-a-rules-question) translates it to the book's language; a direct search does not.
- Semantic search needs the embedding model, which Meilisearch downloads on first use. Until then,
  a semantic or hybrid search falls back to keywords: the response says `keyword` in `mode` and a
  `notice` explains why.
- If the search engine is unavailable, the API answers `503`.

## Shared safety and configuration

- Nothing leaves your machine except the questions and passages sent to a model you configured. See
  [Configuration](configuration.md#remote-model).
- Errors are `application/problem+json`. The [HTTP API](api.md) page lists every route and links to
  the API reference, which shows each request and response.
- Settings for OCR, search and the model are in [Configuration](configuration.md#application-settings).
- Symptoms and fixes are in [Troubleshooting](troubleshooting.md).
