---
title: HTTP API
description: The API reference, the OpenAPI contract, sign-in, errors and a search example from the command line.
---

# HTTP API

The interface has no private channel: a CLI, a script or an MCP server use the same routes.

```{button-link} api-reference.html
:color: primary
:outline:

Open the API reference: every call by module, its parameters, responses and schemas
```

- Contract: [`merlain-api-v1.json`](../contracts/openapi/merlain-api-v1.json) (OpenAPI 3.1),
  published with this site for the reference above, and served at `/openapi/v1.json` to signed-in
  clients of a running instance.
- Errors are `application/problem+json`.
- Sign-in sets the `merlain_session` cookie; it is limited to five attempts per minute and requires
  HTTPS, or `localhost` from the same machine when `Auth__AllowHttpLocalhost` is `true` (the Compose
  default, while the port stays published on loopback).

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
