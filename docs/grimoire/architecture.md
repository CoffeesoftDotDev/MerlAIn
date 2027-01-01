---
title: Grimoire architecture
description: How MerlAIn Grimoire imports books, searches them and answers, and where to change it.
---

# Grimoire architecture

MerlAIn Grimoire runs inside the MerlAIn application, next to
[MerlAIn Core](../core/architecture.md), which provides sign-in, the HTTP API, storage and
telemetry. Every Grimoire feature is an API operation
([ADR 0005](../planning/adrs/0005-api-first.md)). Only the import of a book runs elsewhere: in the
[import worker](../core/architecture.md#import-worker), a second container of the same image.

## Components

```mermaid
flowchart LR
    accTitle: MerlAIn Grimoire components
    accDescr: The web app calls the Grimoire routes of the API, which keep books and page text in PostgreSQL, PDF files in S3 storage and passages in Meilisearch, run Tesseract for OCR and optionally call a remote model.
    UI[Web app<br/>React] -->|/api/v1| G[Grimoire]
    G --> PG[(PostgreSQL)]
    G --> S3[(Garage or S3)]
    G --> MS[(Meilisearch)]
    G --> OCR[PDFium + Tesseract]
    G -.->|optional| LLM[Chat model]
```

| Store | Holds for Grimoire |
| --- | --- |
| PostgreSQL | Books, page text, import logs |
| Meilisearch | Searchable passages and their headings |
| S3 storage (Garage by default) | Original PDF files |
| Server memory | Conversations, until sign-out, expiry or restart ([ADR 0006](../planning/adrs/0006-conversations-limitees-a-la-session.md)) |

## Importing a book

```mermaid
sequenceDiagram
    accTitle: Book import
    accDescr: The API stores the uploaded PDF and publishes the book id to the broker. An import worker receives the request, takes a lease on the book in the database, reads each page from the text layer or by OCR, saves it, splits it into passages and indexes them.
    participant UI as Web app
    participant API
    participant BR as Broker (Dapr pub/sub)
    participant W as Import worker
    participant S3
    participant DB as PostgreSQL
    participant MS as Meilisearch
    UI->>API: POST /api/v1/books (PDF)
    API->>S3: store the file
    API->>BR: publish the book id
    BR->>W: deliver the request
    W->>DB: take the lease on the book
    W->>S3: fetch the file
    loop each page
        W->>W: text layer, or OCR if scanned
        W->>DB: save the page (checkpoint)
        W->>MS: index its passages
    end
    W->>DB: status Ready, Partial or Failed
```

- The request carries only the book id. A failed publish does not fail the upload: the book stays
  `Queued` and the sweeper below hands it back.
- A book is imported by one worker at a time, however many run: the lease in PostgreSQL is taken
  with a conditional update and renewed while the import works, and each write checks it still holds
  it. A sweeper hands back a book that nobody holds and nobody asked for (the request was lost or its
  worker died), so none stays `Queued` or `Processing` for good
  ([ADR 0010](../planning/adrs/0010-worker-import-pub-sub-dapr.md)).
- With `Import__Queue=InProcess`, the default outside Compose, the API keeps the queue in memory
  and imports inside its own process: no broker, sidecar or worker, and the unfinished books are
  taken again at start.
- A page goes to OCR only when it carries an image and little or no selectable text, or when forced
  OCR is requested (at upload through the API, or on retry).
- Pages are split at heading levels 1 to 3, taken from the PDF bookmarks, then from font sizes, or
  from line heights on scanned pages
  ([ADR 0008](../planning/adrs/0008-import-pdf-et-decoupage-par-titres.md)).
- Each saved page is a checkpoint: an interrupted import resumes at the next unsaved page when a
  worker takes the book again. When an import ends, the index of the book is reconciled with its
  saved pages: new passages are written before stale ones are removed.
- A forced-OCR retry keeps the previous text of a page until it has been read again, and keeps it if
  the new read brings nothing.

## Answering a question

```mermaid
sequenceDiagram
    accTitle: Answering a rules question
    accDescr: The Grimoire agent splits the question into search queries, calls the search_rules tool through MCP, receives numbered passages and returns a structured answer whose quote is checked against them.
    participant UI as Web app
    participant A as API and Grimoire
    participant T as search_rules (MCP)
    participant MS as Meilisearch
    participant M as Chat model
    UI->>A: question
    A->>M: instructions + question
    M-->>A: search_rules(1 to 4 queries)
    A->>T: tool call
    T->>MS: one hybrid search per query, in parallel
    T-->>A: passages P1, P2…
    A->>M: tool result
    M-->>A: structured answer with passage ids
    A-->>UI: form, book quote, interpretation, citations
```

The Grimoire is a Microsoft Agent Framework agent with a single read-only tool served by a local
MCP server linked in memory ([ADR 0007](../planning/adrs/0007-retrieval-agentique-multi-intention.md)):

- one query per intent, four at most, searched in parallel and merged by rank;
- at most four tool rounds in one turn;
- quotes are taken from the retrieved passages, never from model text;
- with no model, a timeout or a failed tool, you get the passages instead of an interpretation.

## Code map

| Path | Contents |
| --- | --- |
| `src/MerlAIn.Api/Books/` | Upload, import queue (in process or Dapr), import worker, lease and sweeper, text extraction, OCR, headings, chunking, file storage |
| `src/MerlAIn.Api/Search/` | Meilisearch client, multi-query search, `/search`, replay |
| `src/MerlAIn.Api/Agent/` | Agent instructions, model client, MCP tool gateway, telemetry filters |
| `src/MerlAIn.Api/Answers/` | Conversations (in memory) and answer assembly |
| `web/src/` | Chat, library, import log and PDF page viewer |

Sign-in, the data context and telemetry export are in the
[Core code map](../core/architecture.md#code-map). Milestone 1 is this rulebook chat; what remains is
listed in the [Grimoire PRD](../product/prd/merlain-grimoire-prd.md).
