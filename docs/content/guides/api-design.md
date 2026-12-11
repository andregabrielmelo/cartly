---
title: "Designing the API"
weight: 25
---

# Designing the API

Read this before you add or change an endpoint. An API is a user interface for developers: aim for one a client can guess, with resources and standard HTTP methods. A rule below is a default, not a law. Where a different design serves the client better, use it and record why under [Exceptions](#exceptions). [ADR 022]({{< relref "architecture-decisions/adr-022-pragmatic-resource-oriented-endpoints" >}}) records the decision.

Two references sit behind this page:

- **The [Zalando RESTful API guidelines](https://opensource.zalando.com/restful-api-guidelines/):** the detailed rules. The numbers in brackets below, such as [141], are its rule numbers.
- **Vinay Sahni's [Best practices for a pragmatic RESTful API](https://www.vinaysahni.com/best-practices-for-a-pragmatic-restful-api):** how to weigh those rules in practice, especially for operations that aren't create, read, update or delete.

## Operations that aren't CRUD

Many operations don't map neatly to a method on a resource: check an item, archive something, copy it, accept an invitation. Try these designs in order:

1. **A field of the resource, changed with PATCH.** Fits an operation with no parameters of its own that sets something the resource already has. Checking an item is `PATCH /shopping-lists/{id}/items/{itemId} { "checked": true }`.
2. **A sub-resource that is added with PUT and removed with DELETE.** Fits a state that is on or off and can be reversed, like GitHub's `PUT`/`DELETE /gists/{id}/star`: archiving a list would be `PUT /shopping-lists/{id}/archival`, and restoring it `DELETE` on the same URL (Cartly had this before the simple list, see the backlog). Both are idempotent: repeating one changes nothing.
3. **Creating something in a related collection with POST.** Fits an operation whose result is a new thing:
   - A copy is a new resource: `POST /shopping-lists/{id}/copies`, as GitHub's `POST /repos/{owner}/{repo}/forks`.
   - Accepting an invitation makes a membership: `POST /shopping-lists/{id}/members { "invitationToken": "…" }`.
4. **An action route,** such as `POST /invitations/preview`, only when none of the above fits. That happens when the operation:
   - takes its own parameters;
   - has side effects beyond one resource;
   - isn't idempotent;
   - or when the resource's natural URL can't be used.

   Add every action route to [Exceptions](#exceptions), with its reason.

Don't invent a noun just to avoid a verb. A `POST /invitation-previews` that creates nothing is harder to understand than an honest `POST /invitations/preview`.

## Rules we follow

### URLs

- **Paths use nouns, never verbs** [141][138]. The method says what happens; the path says to what.
- **Use plural, kebab-case names from the domain** [134][129][142]: `/shopping-lists`, `/invitations`. Avoid generic names such as `/lists` or `/items` at the top level.
- **A sub-resource is a path segment under its owner** [143], at most 3 levels deep [147]. For example, `/shopping-lists/{id}/items/{itemId}` and `/shopping-lists/{id}/members/me`.
- **`me` names the caller's own resource:** `/users/me` and `/shopping-lists/{id}/members/me`.
- **Query parameters are snake_case** [130]: `per_page`.
- **Secrets never go in a URL,** whether in the path or the query. URLs reach server and proxy logs, browser history and `Referer` headers. A request that needs a secret sends it in a POST body ([ADR 021]({{< relref "architecture-decisions/adr-021-list-sharing-and-invitations" >}})), even for a read, as Zalando allows when a GET would need a body.

### Methods and status codes

| Method | Use | Success |
|---|---|---|
| `GET` | Read; never changes anything | 200 |
| `POST` | Create in a collection; or, rarely, an action route | 201 with `Location` and the new resource; 200 for an action |
| `PUT` | Create or replace the whole resource at a URL the client knows; idempotent | 200 with the resource |
| `PATCH` | Change only the fields sent (`Optional<T>` in the use case) | 200 with the resource |
| `DELETE` | Remove; idempotent | 204, or 200 with the parent the client is showing |

- **Writes return the resource they changed,** so the client never needs a second request. A list write returns the whole list with its `ETag`.
- **Adding an item to a list is POST with a client-made id** (UUIDv7), so sending it twice still adds one item. The item has no URL of its own to GET, so this isn't a PUT.

| Status | When |
|---|---|
| 400 | The request is invalid: FastEndpoints' `ErrorResponse` when its validator refuses it, or problem details when the use case does (a value object's rule, named with `ForField`); both carry `errors` by field ([ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}})) |
| 401 | Not signed in |
| 403 | Signed in, and the caller can see the resource, but their role doesn't allow the change |
| 404 | Doesn't exist, or the caller may not know it exists (a list you aren't on is 404, never 403) |
| 409 | The resource's state doesn't allow the change (a domain exception, [ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}})), or a race was lost ([ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}})) |
| 412 | The `If-Match` version is stale ([ADR 020]({{< relref "architecture-decisions/adr-020-optimistic-concurrency-xmin-etags" >}}), [ADR 024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}})) [182] |
| 429 | Rate limited, with `Retry-After` ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})) |

### Bodies

- **JSON field names are camelCase,** as ASP.NET Core writes them by default.
- **Money is a decimal amount with the list's currency,** never a float or a number of cents. Dates are `YYYY-MM-DD`, and instants are ISO 8601 in UTC.
- **Errors are problem details** (RFC 9457), never a body built by hand. The one exception is a request its validator refuses, which gets FastEndpoints' `ErrorResponse`, with the same `errors` field map.

### Sorting and searching collections

A collection the API pages also sorts and searches it, so a client never sorts or filters one page as if it were the whole collection ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}})). The parameters follow Vinay Sahni's guide:

- **`sort=<field>` sorts ascending, and `sort=-<field>` descending,** by one field from the list the endpoint documents (`GET /users`: `id`, the default, and `name`; `GET /shopping-lists`: `name`, `store` and `updated`, whose default is `-updated`). A leading `+` isn't used, since it means a space in a query string. Missing values sort last either way, and every order ends with the id, so equal values keep a stable order from page to page. Totals aren't sortable while lists can be in different currencies, since a BRL amount and a USD amount don't compare (TODO.md).
- **`q=<text>` searches,** case- and accent-insensitively, for the text anywhere in the fields the endpoint documents (the user's name; the list's name and store). It's at most 100 characters, and `%`, `_` and `\` in it are matched literally. In Postgres it's `unaccent(column) ILIKE '%' || unaccent({0}) || '%'`, in the query service's `FromSqlRaw`.
- **Both apply before paging,** and the count is the count of what matches. The `Link` header's page links keep them (`HttpContextExtensions.AddPaginationLinks`).
- **An unknown sort field is a 400 on `sort`,** naming the fields it accepts, and a `q` that's too long is a 400 on `q`. Several sort fields (`sort=-updated,name`) aren't accepted until a client needs them.
- **The use case gets them typed:** an enum of the sortable fields (`UserSortField`), a `SortOrder<TField>` (`UseCases/Sorting`) parsed by `SortParameter` (`Web/Extensions`), and the search text. A cached query puts both in its cache key.

### Choosing fields and expanding relations

A GET's response is the resource its endpoint documents. Two parameters let a client shape it without changing what it means ([ADR 039]({{< relref "architecture-decisions/adr-039-fields-and-expand" >}})):

- **`fields=<name>,<name>` returns only those top-level properties,** by their JSON names in any case (`GET /shopping-lists/{id}?fields=name,totals`). The `id` always comes back. On a page it applies to each item, and the page's own fields stay. It's accepted on `GET /shopping-lists`, `/shopping-lists/{id}`, `/users` and `/users/{id}`.
- **`expand=<relation>,<relation>` fills in documented relations** the default response leaves out. `GET /shopping-lists/{id}` documents `owner` (the owner's user) and `members` (each member's user); without them both are null, as in a write's response. An expanded relation comes back whole, even when `fields` leaves it out.
- **No nesting:** `items.name` and `owner.name` aren't accepted. A relation with its own lifecycle, permissions, paging or size gets its own endpoint (`/shopping-lists/{id}/invitations`), never an expansion, and a paged endpoint never expands a large collection.
- **An unknown or nested name is a 400** on `fields` or `expand`, naming what's accepted.
- **The schema documents the whole resource.** A response with `fields` is a subset of it, and the generated types still describe every property.
- **`fields` shapes only the response:** the endpoint calls `HttpContext.SelectFields<TRecord>`, and the serializer leaves the rest out (`Web/ResponseShaping`). The use case, its query and its cache key don't change. **`expand` reaches the use case typed,** as a `[Flags]` enum next to its query (`ShoppingListExpansions`) parsed by `ExpandParameter`, and the handler loads only what's expanded, authorized like the resource itself.

## Exceptions

Where Cartly departs from the guidelines on purpose. Add a row whenever you do.

| Exception | Why | Follow-up |
|---|---|---|
| `POST /invitations/preview` | Reading an invitation is keyed by its secret token, which can't go in a URL. The token goes in a POST body instead, and the action name says that nothing is created. | — |
| `/auth/*` (`login`, `logout`, `register`, `token`, `confirm-email`, …) | Inherited from the template, and shaped like ASP.NET Core Identity's own endpoints. The Angular app, the rate-limit policies and the emailed links all use them, and renaming them to resources (sessions, accounts, password resets) would change all of those for no gain to a client. | Decided: kept |
| `me` instead of Zalando's `self` [143] | Matches the template's existing `/users/me`. | — |
| Enum values in PascalCase (`Kilogram`, `Piece`), not UPPER_SNAKE_CASE [240] | They are the C# names, stored by name in the database too (ADR 019); changing them would add a mapping everywhere and gain clients nothing. | — |
| `GET /shopping-lists/{id}`'s ETag is the list's version whatever `fields` and `expand` select | A strong ETag should name one representation, but clients send it back as `If-Match`, which compares the list's version, not a response's shape. | — |
| PATCH bodies sent as `application/json`, not `application/merge-patch+json` | They work like merge-patch: a field not sent is left unchanged. The difference is that a value is removed with a `clear…` flag (`clearNote`) instead of `null`, which clients find easier to send and read. | — |
