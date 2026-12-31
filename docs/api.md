---
title: HTTP API
description: Routes, authentication, answer streaming, errors and how to change the contract.
---

# HTTP API

The interface has no private channel: a CLI, a script or an MCP server use the same routes.

```{button-link} api-reference.html
:color: primary
:outline:

Open the API reference: every call, its parameters, responses and schemas
```

- Contract: [`merlain-api-v1.json`](../contracts/openapi/merlain-api-v1.json) (OpenAPI 3.1),
  published with this site for the reference above, and served at `/openapi/v1.json` to signed-in
  clients of a running instance.
- Errors are `application/problem+json`.
- Sign-in sets the `merlain_session` cookie; it is limited to five attempts per minute and requires
  HTTPS, or `localhost` from the same machine when `Auth__AllowHttpLocalhost` is `true` (the Compose
  default, while the port stays published on loopback).

## Routes

Routes belong to [MerlAIn Core](core/index.md) or [MerlAIn Grimoire](grimoire/index.md).

| Route | Module | Purpose |
| --- | --- | --- |
| `GET /api/v1/auth/me`, `POST /api/v1/auth/login`, `POST /api/v1/auth/logout` | Core | Session |
| `GET /api/v1/books`, `POST /api/v1/books` | Grimoire | List or upload books |
| `GET /api/v1/books/{id}`, `POST /api/v1/books/{id}/metadata` | Grimoire | Read or correct one book |
| `GET /api/v1/books/{id}/logs` | Grimoire | Import log |
| `POST /api/v1/books/{id}/retry`, `POST /api/v1/books/{id}/reindex` | Grimoire | Retry an import or re-split stored text |
| `GET /api/v1/books/{id}/file` | Grimoire | Download the PDF |
| `POST /api/v1/search` | Grimoire | Cited passages |
| `GET /api/v1/threads`, `POST /api/v1/threads` | Grimoire | List or start conversations |
| `GET /api/v1/threads/{id}`, `POST /api/v1/threads/{id}/messages` | Grimoire | Read or ask a question |
| `GET /api/v1/status` | Core | Optional capabilities (model, OCR) |
| `GET /health` | Core | Liveness, no sign-in |

## Search from the command line

```sh
curl -c cookies.txt -H 'Content-Type: application/json' \
  -d '{"username":"mj","password":"<password>"}' \
  http://localhost:5080/api/v1/auth/login
curl -b cookies.txt -H 'Content-Type: application/json' \
  -d '{"q":"How does Hope work?","limit":3}' \
  http://localhost:5080/api/v1/search
```

`cookies.txt` holds a valid session: don't share it, and delete it after use.

## More

The [client guide](api/ecrire-un-client.md) (in French) covers conversations, retries and
versioning rules in detail.

```{toctree}
:hidden:

api/ecrire-un-client
```
