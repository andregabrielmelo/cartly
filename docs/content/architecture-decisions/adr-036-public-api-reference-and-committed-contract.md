---
title: "ADR 036: A public API reference and a committed contract"
weight: 360
---

# ADR 036: A public API reference and a committed contract

## Status
Accepted. Recorded after the fact. The committed contract came with the template Cartly started from; the public reference was decided on 2026-12-06.

## Context
The API's OpenAPI document is generated from the endpoints. Two questions follow:
- **How does the frontend stay in step with the API?** Hand-written TypeScript interfaces drift silently: a renamed field compiles and fails at runtime.
- **Who may read the reference?** It was Development only. But the API serves a public web app, whose bundle already names every route it calls, so hiding the document hides nothing, and a public reference helps anyone writing a script against the API with a bearer token ([ADR 018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}})).

Alternatives considered:
- **A generated client** (NSwag, Orval). More generated code to review, and it replaces `HttpClient` calls the app already structures as feature services.
- **Generating the types at build time** without committing them. CI and code review wouldn't see a contract change.

## Decision
- **The document is committed** as `backend/openapi/v1.json`, written by `scripts/export-openapi.sh`, which starts the API with `--export-swagger-docs true` and needs no services. The output is byte-identical across runs.
- **The frontend's types are generated from it** with openapi-typescript (`npm run api:generate`) into `src/app/core/types/api-types.ts`, also committed. Feature models are aliases, `ApiSchema<'Name'>`; services keep using `HttpClient`.
- **CI fails when either file is stale:** `Backend` exports the document and diffs it, and `Frontend` regenerates the types and diffs them.
- **The reference is public in every environment:** the document at `/openapi/v1.json` and Scalar at `/scalar/v1`, both anonymous; Swagger UI stays Development only. Calls made from the reference still need a session or a bearer token.
- **Behind the `/api` prefix,** the API takes `X-Forwarded-Prefix` from its known proxies as `PathBase`, so the reference links under `/api`, and the session and antiforgery cookies set `Path=/` so they don't move with it.

## Consequences
- A contract change is visible in review, and the Angular build fails wherever it breaks the app.
- Every endpoint change needs two commands and two committed files; forgetting is a CI failure, not a runtime bug.
- Moving an endpoint's folder changes its operation id in `v1.json`, which is harmless to the app but shows in the diff.
- The route list is public, which it effectively was already; nothing about authorization changes.
- Scalar's page runs an inline script, so it needs a CSP of its own wherever the app's strict one applies (see [The gateway]({{< relref "stack/gateway" >}})).
