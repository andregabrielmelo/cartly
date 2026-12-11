---
title: "OpenAPI and the API contract"
weight: 15
aliases:
  - "/api-reference/"
---

# OpenAPI and the API contract

## Overview
The API describes itself in an [OpenAPI](https://spec.openapis.org/oas/) document, generated from the endpoints by [FastEndpoints.Swagger](https://fast-endpoints.com/docs/swagger-support) (built on [NSwag](https://github.com/RicoSuter/NSwag)): routes, requests, responses, validators, `Summary` texts and XML comments. Nothing is written by hand. [Scalar](https://scalar.com/) renders it as an interactive reference page.

The document is also **committed**, as `backend/openapi/v1.json`, and the frontend's TypeScript types are generated from it with [openapi-typescript](https://openapi-ts.dev/). That makes the contract between the API and the Angular app a file that code review sees and CI checks.

## Why Cartly uses it
- **A contract change is visible.** Renaming a field changes `v1.json` in the same pull request, and the Angular build fails wherever the old name was used.
- **No hand-written client types.** Feature models are aliases of the generated schemas, so they can't drift from the API.
- **A public reference.** The API serves a public web app, which already shows every route it calls, so the reference is public in every environment; calls made from it still need a session or a bearer token.

The decision is [ADR 036]({{< relref "architecture-decisions/adr-036-public-api-reference-and-committed-contract" >}}).

## Configuration
- **The document:** `backend/src/Cartly.Web/Program.cs`, `SwaggerDocument(...)`. `ShortSchemaNames` names schemas after their type alone (`ShoppingListRecord`), and `MarkNonNullablePropsAsRequired()` marks every non-nullable property `required`, so `id` is `string` in TypeScript, not `string | undefined`.
- **XML comments:** `GenerateDocumentationFile` (`backend/Directory.Build.props`) compiles them, and the comments on a request's properties become their descriptions, so editing one changes `v1.json`.
- **The pages:** `backend/src/Cartly.Web/Configurations/MiddlewareConfigurations.cs` maps the document (`/openapi/v1.json`), Scalar (`/scalar/v1`, anonymous) and, in Development only, Swagger UI (`/swagger`).
- **The export:** `backend/src/Cartly.Web/Cartly.Web.csproj` sets `SwaggerExportPath`, and `scripts/export-openapi.sh` runs the API with `--export-swagger-docs true`.
- **The types:** `npm run api:generate` in `frontend/` (`frontend/package.json`) writes `frontend/src/app/core/types/api-types.ts` and formats it.

`backend/src/Cartly.Web/Program.cs`:
```csharp
.SwaggerDocument(o =>
{
    o.ShortSchemaNames = true;
    o.DocumentSettings = s =>
    {
        s.Title = "Cartly API";
        s.Version = "v1";
        s.Description = "REST API for Cartly.";
        // Generated clients (the Angular types) get non-optional fields for non-nullable ones.
        s.MarkNonNullablePropsAsRequired();
    };
```

## Usage in Cartly
**Exporting the document.** `ExportSwaggerDocsAndExitAsync` writes the document and stops the app when it's started with `--export-swagger-docs true`. It runs right after the middleware is set up, before anything connects to Postgres or Redis, so the script needs no services: it passes placeholder settings that only satisfy startup validation, and a random signing key.

`backend/src/Cartly.Web/Program.cs`:
```csharp
await app.UseAppMiddleware();

// `--export-swagger-docs true` writes v1.json (SwaggerExportPath in the csproj) and exits, before
// anything below needs a database (scripts/export-openapi.sh).
await app.ExportSwaggerDocsAndExitAsync("v1");
```

The output is byte-identical across runs, so an unchanged API gives an unchanged file.

**Changing the contract,** in this order:
1. Change an endpoint, request or response.
2. From the repository root, run `scripts/export-openapi.sh`.
3. In `frontend/`, run `npm run api:generate`.
4. Fix what the Angular build now reports, and commit both generated files with the change.

**Using the types.** Feature services keep using Angular's `HttpClient`; they get types, not a generated client. A feature's model file aliases the schemas it uses:

`frontend/src/app/features/shopping-lists/types/shopping-lists-model.ts`:
```ts
export type ShoppingList = ApiSchema<'ShoppingListRecord'>;
```

`ApiSchema<Name>` (`frontend/src/app/core/types/api-schema.ts`) looks a schema up by name, so a renamed or removed schema is a compile error.

**Browsing it.** Locally, open the `web` resource from the Aspire dashboard and go to `/scalar/v1`; through the Angular dev server, `/api/scalar/v1`. Both proxies send `X-Forwarded-Prefix: /api`, which the API turns into `PathBase` when it trusts the proxy, so Scalar and the document's `servers` point under `/api`. The live site's reference is [`/api/scalar/v1`](https://cartly.andremelo.me/api/scalar/v1), and its document `/api/openapi/v1.json`.

## Project conventions
- **Describe every endpoint** in `Configure()`: `Summary` (a summary, a description, an example request, a text per status), `Tags` (the feature) and `Description` (`Accepts`, `Produces`, `ProducesProblem`). Put XML comments on request properties a client needs explained.
- **Regenerate and commit both files** whenever the contract changes. CI's `Backend` job exports the document and fails if it differs from `v1.json`; the `Frontend` job regenerates the types and fails if they differ from `api-types.ts`. `dotnet scripts/BuildTestFormat.cs` regenerates both and reports it.
- **Alias, don't copy.** A frontend type for an API shape is `ApiSchema<'Name'>`, or a `Partial`/`Omit` of one, never a hand-written interface.
- **Errors are documented by shape:** a failure from a use case is an [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) problem details response, and a validation failure is FastEndpoints' `ErrorResponse`; both carry an `errors` object of camelCase field name to messages on a 400 ([ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}})). A 401 or 403 from the authentication or authorization layer (no session, a missing permission) has an empty body.
- **Routes are unversioned** (`/shopping-lists`). When the API gets outside clients and needs a breaking change, add FastEndpoints' URL versioning; the full template's ADR 015 shows how.

## Gotchas and limitations
- **Operation ids come from namespaces.** Moving or renaming an endpoint's folder changes its operation id in `v1.json`. The Angular app uses only schema names, so that change is harmless, but it shows up in the diff.
- **Two types with one name collide.** With `ShortSchemaNames`, two request or response types of the same name in different namespaces get one schema. Name types after their endpoint (`AddShoppingListItemRequest`) and it can't happen.
- **OpenAPI 3.0 only.** NSwag generates OpenAPI 3.0.x; the specification has moved on to 3.1 and 3.2. Getting 3.1 means switching to .NET's own `Microsoft.AspNetCore.OpenApi`, which doesn't read FastEndpoints' metadata the same way, so Cartly doesn't.
- **Scalar behind the gateway.** Scalar's page starts with an inline script, which the app's CSP on the gateway's `/api` route blocks, and the API doesn't trust the gateway's forwarded headers yet, so the prefix is lost there too. The document itself is unaffected ([The gateway]({{< relref "stack/gateway" >}}), Gotchas).
- **The cookies don't follow the prefix.** The session and antiforgery cookies set `Path=/` explicitly, or they'd be scoped to `/api` once `PathBase` is set.

## Further reading
- [FastEndpoints: Swagger support](https://fast-endpoints.com/docs/swagger-support), including exporting documents.
- [openapi-typescript](https://openapi-ts.dev/introduction).
- [Scalar for ASP.NET Core](https://guides.scalar.com/scalar/scalar-api-references/integrations/net-aspnet-core).
- `ApiReference` (functional tests) checks what each environment serves.
