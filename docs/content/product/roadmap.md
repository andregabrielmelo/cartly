---
title: "Roadmap"
weight: 10
aliases:
  - "/roadmap/"
---

# Cartly roadmap

## Context

Cartly is an app for creating, sharing and managing shopping lists for trips to the supermarket, with an optional price and quantity for each item and the list's total. Generating lists from receipts and invoices is in the [backlog]({{< relref "product/backlog" >}}).

It started from [dotnet-angular-aspire-template-simple](https://github.com/andregabrielmelo/dotnet-angular-aspire-template-simple) at `e7d6364`. An earlier version of this roadmap targeted the full template (Keycloak with a backend for frontend, `/v1` routes, an outbox, auditing, Hangfire, S3). This version is rewritten for the simple base, which has:

- Clean Architecture .NET (now .NET 11) with FastEndpoints, Mediator, EF Core with Postgres (snake_case), Vogen, Ardalis.Result (C# union results since ADR 040) and Specification.
- Cookie sign-in with ASP.NET Core Identity, accounts with email confirmation, roles and permissions as smart enums, and rate limiting.
- HybridCache with Redis, email through MailKit (Mailpit in development), Angular with Tailwind, all orchestrated by Aspire.

Follow `AGENTS.md`, `CLAUDE.md` and the guides (endpoints: [Designing the API]({{< relref "guides/api-design" >}})), plus Gitflow and Conventional Commits.

### Feature research (summary)

These come from comparing AnyList, OurGroceries, Listonic, Bring!, List Ease, Shopping Share and Almost Out:

- **Core in every app:** shared lists that sync, grouping by category, ticked items moving to the bottom, quantities and units, and notes.
- **Common:** a history of past trips and "add again", a running total and budget, and autocomplete from history.
- **Rare, so a way to stand out:** price history per item. Importing the NFC-e QR code (see the backlog) also fits Brazil well.

---

## 1. Domain

Cartly starts as a **simple shopping list**: create lists, share them, edit them together, add, change, check and remove items the way a paper list works, and see the total. Everything else that an earlier version had (budgets, completing trips and the history, archiving, "shop again", changing a list's currency, categories, reordering, Editor/Viewer roles, the mine/shared filter and price per kg) is in the [backlog]({{< relref "product/backlog" >}}), to come back one at a time when it's needed.

### Primitives

- **Vogen** for IDs and single values: `ShoppingListId`, `ShoppingListItemId`, `InvitationId` (UUIDv7 `Guid`s, so a client can make an item ID itself and lists can't be enumerated), `ShoppingListName` (1–100 chars), `ShoppingListItemName` (1–100), `StoreName` (≤ 100, plain text until stores become an aggregate, see `TODO.md`), `ShoppingListItemNote` (≤ 500).
- **Closed sets, stored by name** (ADR 019): SmartEnums where each value carries data, `Currency` and `MeasurementUnit`. `ShoppingListRole` (Owner, Member) is never stored: the owner is the list's `OwnerId`, and anyone in its members is a Member.

### Money, quantity and price

- `Currency`: `BRL`, `USD`, `EUR`, each with `Code`, `MinorUnits` (2) and `Symbol`. A list's currency is chosen when it's created (the form offers BRL first) and fixed from then on; every price on it is in that currency.
- `Money(Amount, Currency)`: never more decimals than the currency allows (too many is rejected, not rounded). A given amount (`Money.Create`, `TryCreate`) is ≥ 0; a difference (`Subtract`, `Negate`) may be negative. `Add`, `Subtract` and comparison (`CompareTo`, `<`, `>`) across currencies throw. `Allocate(ratios)` splits an amount without losing a minor unit (Fowler's allocate).
- `ExchangeRate(From, To, Rate)`: a rate more precise than either currency, so a type of its own; `Convert(money)` rounds to the target currency. A list's currency still never changes.
- `MeasurementUnit`: `Piece`, `Pack`, `Kilogram`, `Gram`, `Liter`, `Milliliter`; pieces and packs are counted whole (`AllowsFraction`). Kilograms convert to grams and liters to milliliters through each unit's `BaseUnit` and `ToBaseFactor`; pieces and packs convert to nothing else.
- `Quantity(Value, Unit)`: > 0, at most 3 decimals, a whole number for pieces and packs. Optional on an item; a missing quantity counts as 1 in totals. `ConvertTo`, `Add` (in the finer unit) and comparison work within a unit's kind and throw across kinds; `ConvertTo` and `Times` go through `Create`, so a result too precise or a fraction of pieces throws, and is never rounded.
- **Prices follow a fiscal receipt** (NFC-e: QTD, UN, VL UNIT, VL TOTAL).
  - An item's optional `UnitPrice` is a plain `Money`: the price of one unit of its measurement unit ("Milk 2 pc × R$ 5.99 = R$ 11.98", "Potato 2.083 kg × R$ 5.99/kg = R$ 12.48").
  - The line total is always calculated, never entered on its own: unit price × quantity, rounded to the currency's minor units, halves away from zero (`Money.Times`).
- **Rounding when a total is typed:**
  - the editor shows a unit price and a total, each filled in from the other;
  - only the unit price is stored, as the total ÷ quantity rounded to the currency (`Money.PerUnit`);
  - so R$ 10.00 for 3 is 3.33 each and 9.99 for the line. This is a deliberate simplification: NF-e allows unit prices up to 10 decimals, and more precision is in the backlog.
- **Currency-aware domain, locale-aware presentation, nothing country-specific.**
  - Precision and rounding come from the currency (ISO 4217 minor units), never a fixed 2.
  - Formatting is `Intl.NumberFormat` in the reader's locale.
  - A kilogram means the same everywhere.
- An item stores its `Quantity` and `UnitPrice` whole (EF Core complex types), and its `LineTotal`'s amount (`LineTotalAmount`, column `line_total`), so list summaries add it up in SQL. In the domain, `LineTotal` is a `Money` and the totals add it with `Money.Add`.

### Items and totals

- **Item fields:** `Id` (may come from the client, which makes adding idempotent), `Name`, `Note?`, `Quantity?`, `UnitPrice?`, `LineTotal?`, `IsChecked`, `Position` (the order it was added in), `AddedBy`, `AddedAtUtc`, `CheckedBy?`, `CheckedAtUtc?`.
- **Like a paper list:** add an item at the end, edit it at any time, check it when it goes in the cart (absolute, never a toggle, so repeating it is harmless), and remove it. Checked items show at the bottom.
- **Totals:** `Total` (every priced item), `CartTotal` (the checked ones), and `PricedItemCount` of `ItemCount` ("total of 5 of 8 items").

---

## 2. Concurrency (ADRs 020, 024 and 038)

The aggregate's version is an application-managed `int` on the list root (ADR 024): every change to the aggregate, even to one item, increases it, so the root row is written and the version covers the items too.

| Operation | Examples | If-Match | On a race |
|---|---|---|---|
| Item intents | add (client ID), edit, check, uncheck, remove | not used | 409: every write saves once and nothing retries ([ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}})). Adding an item whose ID is already there adds nothing, and removing one that's already gone succeeds; editing or checking one that's gone gives 404. |
| List changes | rename, change the store, delete | optional, honored | A stale If-Match gives 412; a race without it gives 409. |

Reads and writes that return a list send its `ETag`. The client uses the list returned by each write, and on 409 or 412 reloads the list by itself and says it changed; the person then decides with fresh data.

---

## 3. Sharing and security (ADR 021)

### Authorization

Enforced in each use case (`ShoppingList.RoleOf` and `IsOwnedBy`, with `ICurrentUser`); no new permissions.

| Action | Owner | Member | Anyone else |
|---|---|---|---|
| Read the list, add, change, check and remove items | ✓ | ✓ | **404** |
| Rename, change the store, delete | ✓ | 403 | 404 |
| Invite, list and revoke invitations, remove members | ✓ | 403 | 404 |
| Leave | — (delete instead) | ✓ | 404 |

- Membership is checked against the database on every request. List queries are never cached.
- Deleting a user deletes the lists they own, their memberships and the invitations they made (foreign keys with cascade).

### Invitations (`Invitation` aggregate)

- **Its list:** an invitation doesn't know which list it opens; the list links it (`ShoppingListInvitation`, ADR 047). Deleting the list deletes its invitations.
- **Token:** 32 random bytes, base64url, made by the create use case. Only its keyed hash (HMAC-SHA256 under `TokenHashing:Key`, through `ITokenHasher`) is stored, so the link is shown once. The link puts it in the URL fragment, `https://…/invite#t=<token>`, which never reaches servers, logs or `Referer`.
- **Limits:** expiry 7 days by default, at most 30. An email invite is single use; a link invite allows `MaxUses` 1–20 (default 1). At most 20 open invitations and 50 members per list.
- **Email binding:** an email invite can only be accepted by a user whose **confirmed** Identity email matches the invitee address (case-insensitive); otherwise 403.
- **Accept:** `POST /shopping-lists/{id}/members { invitationToken }`, signed in, never a `GET`: accepting creates the caller's membership (ADR 022). One save increments `Uses` under the invitation's version, so two people can't both use a single-use token. Idempotent for someone already on the list. A token for another list is the same 404.
- **Preview:** `POST /invitations/preview { token }` returns only the list's id and name and the inviter's name.
- **Errors:** an invalid, expired, revoked or used-up token, or one for a deleted list, all give the same 404.
- **Rate limits:** one `invitations` policy on create, preview and accept, partitioned by user.
- **Email delivery:** after the save, a domain event handler (`InvitationCreatedEventHandler`) sends an `InvitationEmail` through `IEmailSender`; Infrastructure builds the link, renders the template and sends it. There is no outbox in this base: a failed send is logged, and the owner always gets the link to share. The token is never logged.

### Removing a member

A removed member (or one who leaves) gets 404 on their next request; a shared list's data belongs to the list. Items they added stay, shown as "former member".

---

## 4. Delivery

Each phase is a `feature/*` branch with a PR into `develop`, a full vertical slice with tests, the OpenAPI export and the regenerated client.

### Milestone 1: shopping together

**Phase 0: Bootstrap** — done.
Started from the simple template at `e7d6364`, renamed to Cartly, with this roadmap and the backlog.

**Phase 1: Personal lists (`feature/shopping-lists`)** — done.
Sections 1 and 2: the domain, concurrency, persistence, endpoints, and the frontend (the lists page with each list's total; the list page with quick add, check-off with the cart at the bottom, the item editor and the totals). Simplified afterwards to the essentials; the extras it first had are in the backlog.

**Phase 2: Sharing (`feature/list-sharing`)** — done.
Section 3: members, email and link invitations, accept and preview, revoke, leave and remove; a share panel and the `/invite` page.

**Phase 3: Real time (`feature/realtime-lists`)** — next.
A SignalR hub that only sends `ListChanged { listId, version }` and `AccessRevoked { listId }`; changes stay on the HTTP endpoints. This base has no backend for frontend, so the hub authenticates with the session cookie: WebSockets only, an exact-match `Origin` check on the upgrade (cookies make cross-site WebSocket hijacking possible), a membership check on `JoinList`, at most 10 joined lists per connection, and a 4 KB message limit. Removing a member drops their connections from the list's group. Needs a Redis backplane and a connection registry for more than one instance, and an ADR.

**Phase 4: A usable app (`feature/mvp-polish`)** — in progress.
Done: Cartly's own home page and branding, the phone layout (dialogs that scroll and fit the screen), and the production deployment ([release 1.0.0](https://github.com/andregabrielmelo/cartly/releases/tag/v1.0.0), live at [cartly.andremelo.me](https://cartly.andremelo.me), [Deploying]({{< relref "guides/deploying" >}})). Left: extend the Playwright journey, which today only signs in (`EndToEnd/SignIn`): A creates a list and invites B, B accepts, B checks an item and A sees it, A adds prices and sees the total, A removes B and B loses access.

Milestone 1 is done when that journey passes and two phones can shop one list together.

### Milestone 2: Insights

Each needs something the simple list left out, brought back from the backlog first:

- Autocomplete: `GET /items/suggestions?q=`, ranked by how often and how recently an item was added (needs a normalized item name).
- Price history per item, comparing prices per kilogram, liter or piece (needs units with a dimension and a price per base unit, and the history of completed trips).
- Spending per month (needs completed trips).

### Milestone 3: Backlog

See [Backlog]({{< relref "product/backlog" >}}).
