---
title: Architecture
description: Services, project layout, import and question flows, and where to change things.
---

# Architecture

MerlAIn is one .NET 10 application that serves both the HTTP API and the built React interface,
backed by three services. Every feature is an API operation
([ADR 0005](planning/adrs/0005-api-first.md)); the web app is one client among others.

## Components

```mermaid
flowchart LR
    accTitle: MerlAIn components
    accDescr: The browser calls the API, which stores data in PostgreSQL, search passages in Meilisearch and PDF files in S3 storage, runs Tesseract for OCR, optionally calls a remote model, and sends telemetry to the Aspire Dashboard.
    UI[Web app<br/>React] -->|/api/v1| API[MerlAIn API<br/>ASP.NET Core]
    API --> PG[(PostgreSQL)]
    API --> MS[(Meilisearch)]
    API --> S3[(Garage or S3)]
    API --> OCR[PDFium + Tesseract]
    API -.->|optional| LLM[Chat model]
    API -.->|OTLP| OT[Aspire Dashboard]
```

| Store | Holds |
| --- | --- |
| PostgreSQL | Account, sessions, books, page text, import logs |
| Meilisearch | Searchable passages and their headings |
| Garage (S3) | Original PDF files |
| Server memory | Conversations, until sign-out, expiry or restart ([ADR 0006](planning/adrs/0006-conversations-limitees-a-la-session.md)) |

## Importing a book

```mermaid
sequenceDiagram
    accTitle: Book import
    accDescr: The API stores the uploaded PDF and queues it. A background worker reads each page from the text layer or by OCR, saves it, splits it into passages and indexes them.
    participant UI as Web app
    participant API
    participant W as Import worker
    participant S3
    participant DB as PostgreSQL
    participant MS as Meilisearch
    UI->>API: POST /api/v1/books (PDF)
    API->>S3: store the file
    API->>W: queue the book
    W->>S3: fetch the file
    loop each page
        W->>W: text layer, or OCR if scanned
        W->>DB: save the page (checkpoint)
        W->>MS: index its passages
    end
    W->>DB: status Ready, Partial or Failed
```

- A page goes to OCR only when it carries an image and little or no selectable text, or when forced
  OCR is requested (at upload through the API, or on retry).
- Pages are split at heading levels 1 to 3, taken from the PDF bookmarks, then from font sizes, or
  from line heights on scanned pages
  ([ADR 0008](planning/adrs/0008-import-pdf-et-decoupage-par-titres.md)).
- Each saved page is a checkpoint: an interrupted import resumes at the next start.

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
MCP server linked in memory ([ADR 0007](planning/adrs/0007-retrieval-agentique-multi-intention.md)):

- one query per intent, four at most, searched in parallel and merged by rank;
- at most four tool rounds in one turn;
- quotes are taken from the retrieved passages, never from model text;
- with no model, a timeout or a failed tool, you get the passages instead of an interpretation.

## Code map

| Path | Contents |
| --- | --- |
| `src/MerlAIn.Api/Program.cs` | Composition: services, telemetry, routes, admin and replay commands |
| `src/MerlAIn.Api/Auth/` | Single local account, session cookie, admin commands |
| `src/MerlAIn.Api/Books/` | Upload, import queue and worker, text extraction, OCR, headings, chunking, file storage |
| `src/MerlAIn.Api/Search/` | Meilisearch client, multi-query search, `/search`, replay |
| `src/MerlAIn.Api/Agent/` | Agent instructions, MCP tool gateway, telemetry filters |
| `src/MerlAIn.Api/Answers/` | Conversations (in memory) and answer assembly |
| `src/MerlAIn.Api/Data/` | EF Core model and migrations, applied at startup |
| `web/src/` | React interface: chat, library, import log, PDF page viewer |
| `contracts/openapi/` | Versioned API contract |
| `tests/MerlAIn.Api.Tests/` | API tests |

## Project status

Milestone 1 is the rulebook chat. Campaigns, several users, session capture and world building
appear in the [product records](records.md) but are drafts, not approved scope.
