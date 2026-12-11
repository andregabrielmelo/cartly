---
title: "ADR 039: Clients choose fields and expand documented relations"
weight: 390
---

# ADR 039: Clients choose fields and expand documented relations

## Status
Accepted.

## Context
Every GET had one fixed response, and query parameters only changed how it was retrieved (`page`, `per_page`, `sort`, `q`; [ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}})). Two needs follow from that:
- **Smaller responses.** A client that shows a list's name and total still received its items, members and users.
- **Related data on request.** `GET /shopping-lists/{id}` always ran a second query for the owner's and members' names, whether the client showed them or not, and there was no way to ask for a relation the default response leaves out.

Alternatives considered:
- **OData (`$select`, `$expand`).** It translates the query into the database projection, but it exposes navigation properties, nesting and filters that have to be capped one by one, and it brings its own conventions to every endpoint.
- **JSON:API (`fields[type]`, `include`).** It's a whole document format (resources, relationships, `included`), much more than two parameters.
- **GraphQL.** It's the usual answer when clients shape every response, and it's a second API.
- **`view` (Google AIP-157):** a few predefined shapes (`basic`, `full`). Each is easy to document and type, but every new screen needs a new view on the server.
- **Endpoint-specific DTOs only.** This was the previous rule. It stays the default: a relation with its own lifecycle, permissions, paging or size still gets its own endpoint (`/shopping-lists/{id}/invitations`).

## Decision
- **`fields` picks a resource's top-level properties:** `?fields=name,totals`.
  - Names are the response's JSON names, comma-separated, in any case. The `id` always comes back.
  - On a page it applies to each item, and the page around them stays whole.
  - Nested names (`items.name`) and unknown names are a 400 on `fields` that lists the accepted names.
  - It's accepted on `GET /shopping-lists`, `/shopping-lists/{id}`, `/users` and `/users/{id}`.
- **`fields` shapes the response, not the query.** The endpoint records the selection on the request (`HttpContext.SelectFields<TRecord>`), and a `JsonTypeInfo` modifier on both response serializers, ASP.NET Core's and FastEndpoints' (`SparseFieldsModifier`), leaves the other properties of that record type out.
  - Use cases, specifications and cache keys don't change, so a cached query serves every selection from one entry.
  - The database work is the same; only the payload shrinks.
- **`expand` names documented relations:** `?expand=owner,members` on `GET /shopping-lists/{id}`. Each relation is a value of a `[Flags]` enum next to its query (`ShoppingListExpansions`), parsed by `ExpandParameter`.
  - Unknown, nested (`owner.name`), numeric and `none` values are a 400 on `expand`.
  - The handler loads only what's expanded, with a specification it chooses. An `Include` is never built from the client's text.
  - An expanded relation comes back whole, even when `fields` leaves it out.
  - An expansion is authorized like the resource itself; a relation that needs its own check gets one in the handler.
  - No nesting, and no large collections on a paged endpoint.
- **Users on a list are opt-in.** Without `expand`, a list's `owner` and each member's `user` are null, as in a write's response, and no users are loaded.
- **The contract describes the whole resource.** The OpenAPI schemas, and the TypeScript types generated from them, are the response without `fields`. The parameter's documentation says a selection returns a subset. The Angular app never sends `fields`, so its types stay exact.
- **The ETag stays the version** whatever the shape. `If-Match` compares versions, not representations (api-design.md, Exceptions).

## Consequences
- **Breaking:** a client that read the owner's or members' names from `GET /shopping-lists/{id}` now sends `expand=owner,members`. The Angular app's `ShoppingListsService.get` does.
- A client that sends `fields` gets responses its generated types describe as complete. That's the price of one schema per resource instead of one per combination.
- A new shapeable GET follows the recipe in `.claude/rules/endpoints.md`: a `Fields` property and validator rule, an expansions enum for any relations, `SelectFields` in the endpoint, and tests.
- If a measured need appears, `fields` can later reach the query service's projection. The parameter stays the same.
