---
title: "Roadmap"
weight: 5
---

# Cartly roadmap

## Context

Cartly is an app for creating, sharing and managing shopping lists for trips to the supermarket. It keeps a history of past trips, and an optional price and quantity for each item. Generating lists from receipts and invoices is in the [backlog]({{< relref "backlog" >}}).

It started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`. An earlier version of this roadmap targeted the full template (Keycloak with a backend for frontend, `/v1` routes, an outbox, auditing, Hangfire, S3). This version is rewritten for the simple base, which has:

- Clean Architecture .NET 10 with FastEndpoints, Mediator, EF Core with Postgres (snake_case), Vogen, Ardalis.Result and Specification.
- Cookie sign-in with ASP.NET Core Identity, accounts with email confirmation, roles and permissions as smart enums, and rate limiting.
- HybridCache with Redis, email through MailKit (Mailpit in development), Angular with Tailwind, all orchestrated by Aspire.

Follow `AGENTS.md`, `CLAUDE.md` and the guides, plus Gitflow and Conventional Commits.

### Feature research (summary)

These come from comparing AnyList, OurGroceries, Listonic, Bring!, List Ease, Shopping Share and Almost Out:

- **Core in every app:** shared lists that sync, grouping by category, ticked items moving to the bottom, quantities and units, and notes.
- **Common:** a history of past trips and "add again", a running total and budget, and autocomplete from history.
- **Rare, so a way to stand out:** price history per item. Importing the NFC-e QR code (see the backlog) also fits Brazil well.

---

## 1. Domain

### Primitives

- **Vogen** for IDs and single values: `ShoppingListId`, `ShoppingListItemId`, `ListInvitationId` (UUIDv7 `Guid`s, so a client can make an item ID itself and lists can't be enumerated), `ShoppingListName` (1–100 chars), `ShoppingListItemName` (1–100), `StoreName` (≤ 100), `ShoppingListItemNote` (≤ 500).
- **Closed sets, stored by name** (ADR 019): plain enums for `PriceBasis`, `ShoppingListStatus`, `ShoppingListItemState`, `ShoppingListItemCategory`, `BudgetStatus` and `ShoppingListRole`; SmartEnums only where each value carries data, `Currency` and `MeasurementUnit`.

### Money, quantity and price

- `Currency`: `BRL`, `USD`, `EUR`, each with `Code`, `MinorUnits` (2) and `Symbol`. Each list has one currency, chosen when it's created; the default is the `ShoppingLists:DefaultCurrency` setting (BRL). It can change only while no item has a price, so prices are never converted silently. Reports never add different currencies together.
- `Money(Amount, Currency)`: ≥ 0, with no more decimals than the currency allows (too many is rejected, not rounded). Arithmetic across currencies throws. Stored as `numeric(12,2)`; items use the list's currency.
- `MeasurementUnit`: `Piece`, `Pack`, `Kilogram`, `Gram`, `Liter`, `Milliliter`, each with a `Dimension` (Count, Mass, Volume), a `ToBaseFactor` (g → kg is 0.001) and `AllowsFraction` (false for Piece and Pack).
- `Quantity(Value, Unit)`: > 0, at most 3 decimals, a whole number for units without fractions. Stored as `numeric(12,3)`. Optional on an item; a missing quantity counts as 1 Piece in totals.
- `Price(Money, PriceBasis)`, optional: `PerUnit` (R$ 12.99/kg, line total = amount × quantity) or `LineTotal` ("3 for R$ 10").
- Line totals are rounded `AwayFromZero` to the currency's minor units, as receipts do. List totals add the rounded line totals. The aggregate keeps each item's `LineTotal` and `PricePerBaseUnit` (per kg, l or piece; null without a quantity) as columns, so later analytics can use plain SQL.

### Budget and totals

The budget is an optional `Money` > 0 in the list's currency. It only warns. The list DTO carries:

- `PlannedTotal`: items that are not `NotPurchased`.
- `CartTotal`: items that are `InCart` or `Purchased`.
- `PricedItemCount` and `ItemCount` ("total of 5 of 8 items").
- `BudgetStatus` on `PlannedTotal`: `NoBudget`, `Unknown` (nothing priced), `Under`, `Near` (≥ 90%), `Over`.

### Lifecycle

| From → To | Method | Who | Effect |
|---|---|---|---|
| Active → Completed | `Complete(shoppedOn, carryOver)` | owner, editor | Needs ≥ 1 item `InCart`. `InCart` → `Purchased`, `ToBuy` → `NotPurchased`, and with carry-over those are also copied to a new Active list. Records `CompletedAtUtc`, `CompletedBy` and `ShoppedOn` (the user's local date). |
| Completed → Active | `Reopen()` | owner | Reverses the mapping; the list leaves the history. |
| Active / Completed → Archived | `Archive()` | owner | Set aside. Archived lists are never in the history. |
| Archived → previous | `Restore()` | owner | Back to Active or Completed. |
| any → deleted | `Delete` | owner | Hard delete, cascading to items, members and invitations. |
| any → new Active | `Duplicate` | any member | "Shop this again": copies the items as `ToBuy`, without check data. |

`ShoppingListItemState`: `ToBuy` and `InCart` on Active lists, `Purchased` and `NotPurchased` on Completed ones. Check and uncheck are absolute operations, never toggles, so they're idempotent.

**Completed lists can be corrected**, because prices are often entered later from the receipt: price, quantity and unit, and Purchased ↔ NotPurchased. Adding, removing, reordering or renaming needs a reopen. The history only uses Completed lists and their `ShoppedOn`.

### Item fields

`Id` (may be client-supplied, which makes add idempotent), `Name`, `NormalizedName` (lowercase, no accents, collapsed spaces), `Category` (Produce, Bakery, Meat, Dairy, Frozen, Pantry, Beverages, Household, PersonalCare, Other, in that order), `Note`, `Quantity?`, `Price?`, the derived `LineTotal?` and `PricePerBaseUnit?`, `State`, `Position` (a `double`, the midpoint between neighbors on a move, rebalanced below a 1e-9 gap), `AddedBy`, `AddedAtUtc`, `CheckedBy?`, `CheckedAtUtc?`.

---

## 2. Concurrency (ADR 020)

The aggregate's version is the list root's Postgres `xmin`, and every change to the aggregate updates the root row (`TimestampInterceptor` moves its `UpdatedAtUtc` forward), so the version covers the items too.

| Operation | Examples | If-Match | On a race |
|---|---|---|---|
| Item intents | add (client ID), check, uncheck, remove, move, edit item | not used | The server discards its changes, reloads and applies the intent again, up to 3 times, then 409. Removing an item that's already gone succeeds; editing or checking one gives 404. |
| List metadata and lifecycle | rename, store, budget, currency, complete, reopen, archive, restore | optional, honored | A stale If-Match gives 412; a race without it gives 409. |

Reads and writes that return a list send its `ETag`. The client uses the list returned by each write, and on 409 or 412 refetches and says "the list changed". Per-item ETags and a required If-Match (428) were left out on purpose; they can come with real time.

---

## 3. Sharing and security (ADR 021)

### Authorization matrix

Enforced in the use cases through `ShoppingListAccess` and `ICurrentUser`; no new permissions.

| Action | Owner | Editor | Viewer | Non-member |
|---|---|---|---|---|
| Read the list or its history, duplicate | ✓ | ✓ | ✓ | **404** |
| Change items, complete, correct prices | ✓ | ✓ | 403 | 404 |
| Rename, budget, currency, reopen, archive, restore, delete | ✓ | 403 | 403 | 404 |
| Invite, revoke invites, change roles, remove members | ✓ | 403 | 403 | 404 |
| Leave | — (delete instead; transferring ownership is in the backlog) | ✓ | ✓ | 404 |

- Membership is checked against the database on every request. List queries are never cached.
- Deleting a user deletes the lists they own and their memberships (foreign keys with cascade).

### Invitations (`ListInvitation` aggregate)

- **Token:** 32 random bytes from `RandomNumberGenerator`, base64url. Only its SHA-256 hash is stored, so the link is shown once. The link puts it in the URL fragment, `https://…/invite#t=<token>`, which never reaches servers, logs or `Referer`.
- **Limits:** expiry 7 days by default, at most 30. An email invite is single use; a link invite allows `MaxUses` 1–20 (default 1). Role Editor or Viewer, never Owner. At most 20 open invitations and 50 members per list.
- **Email binding:** an email invite can only be accepted by a user whose **confirmed** Identity email matches the invitee address (case-insensitive); otherwise 403.
- **Accept:** `POST /invitations/accept { token }`, signed in, never a `GET`. One save increments `Uses` under the invitation's `xmin`, so two people can't both use a single-use token. Idempotent: an existing member gets 200 and keeps their role.
- **Preview:** `POST /invitations/preview { token }` returns only the list name, the inviter's name and the role.
- **Errors:** an invalid, expired, revoked or used-up token, or one for a deleted list, all give the same 404.
- **Rate limits:** one `invitations` policy on create, preview and accept, partitioned by user.
- **Email delivery:** a `ListInvitationCreatedEvent` is dispatched after the save, and its Core handler sends the email through `IEmailSender`. There is no outbox in this base: a failed send is logged, and the owner can still create a link. The token is never logged.

### Removing a member

A removed member (or one who leaves) gets 404 on their next request and loses the list's history too; a shared list's data belongs to the list. Items they added stay, shown as "former member".

### Personal and shared history

The history shows Completed lists the user can currently access, tagged "Mine" or "Shared by <owner>", with a filter. Analytics (Milestone 2) will add a `PersonalScope` (items the user added or checked, on lists they can access) and a `ListScope`, and never anything global.

---

## 4. Delivery

Each phase is a `feature/*` branch with a PR into `develop`, a full vertical slice with tests, the OpenAPI export and the regenerated client.

### Milestone 1: shopping together

**Phase 0: Bootstrap** — done.
Started from the simple template at `e7d6364`, renamed to Cartly, with this roadmap and the backlog.

**Phase 1: Personal lists (`feature/shopping-lists`)** — done.
Sections 1 and 2: the domain, concurrency, persistence, endpoints, and the frontend (lists page with Active, Completed and Archived tabs; list page with quick add, category groups, check-off, item editor, totals and budget bar, the complete-trip dialog, and corrections). The Completed tab is the history, sorted by `ShoppedOn`, with "shop this again".

**Phase 2: Sharing (`feature/list-sharing`)** — done.
Section 3: members and roles, email and link invitations, accept and preview, revoke, leave and remove; a share dialog, the `/invite` page, and the Mine/Shared filter on the history.

**Phase 3: Real time (`feature/realtime-lists`)** — next.
A SignalR hub that only sends `ListChanged { listId, version }` and `AccessRevoked { listId }`; changes stay on the HTTP endpoints. This base has no backend for frontend, so the hub authenticates with the session cookie: WebSockets only, an exact-match `Origin` check on the upgrade (cookies make cross-site WebSocket hijacking possible), a membership check on `JoinList`, at most 10 joined lists per connection, and a 4 KB message limit. Removing a member drops their connections from the list's group. Needs a Redis backplane and a connection registry for more than one instance, and an ADR.

**Phase 4: A usable app (`feature/mvp-polish`)**
Replace the template's home page and branding, finish the phone layout, and extend the Playwright journey: A creates a list and invites B, B accepts, B checks an item and A sees it, A adds prices and completes the trip, A removes B and B loses access.

Milestone 1 is done when that journey passes and two phones can shop one list together.

### Milestone 2: Insights

- Autocomplete: `GET /items/suggestions?q=&scope=`, ranked by how often and how recently an item was bought.
- Price history per `NormalizedName`, comparing `PricePerBaseUnit` within one `Dimension`, with a sparkline.
- Spending per month and category, per currency.
- An index on `normalized_name` filtered to Completed lists.

### Milestone 3: Backlog

See [Backlog]({{< relref "backlog" >}}).
