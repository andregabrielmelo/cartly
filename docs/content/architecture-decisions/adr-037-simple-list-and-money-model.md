---
title: "ADR 037: The simple shopping list and its money model"
weight: 370
---

# ADR 037: The simple shopping list and its money model

## Status
Accepted. Recorded after the fact; decided between 2026-11-28 and 2026-11-29. Supersedes in part [ADR 019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}}) (the enums that went away), [ADR 020]({{< relref "architecture-decisions/adr-020-optimistic-concurrency-xmin-etags" >}}) (the list's lifecycle), [ADR 021]({{< relref "architecture-decisions/adr-021-list-sharing-and-invitations" >}}) (roles and the access service) and [ADR 022]({{< relref "architecture-decisions/adr-022-pragmatic-resource-oriented-endpoints" >}}) (the lifecycle routes).

## Context
The first shopping list carried much more than a trip to the supermarket needs: a lifecycle (complete, reopen, archive, restore, copy), budgets, categories, item states, Editor and Viewer roles, several price bases (per unit, per kilogram, a total), unit conversion, and an access service that decided every action. Each feature had its tests, routes and UI, and together they made every change slow and the app harder to use.

Money had its own questions: how to keep totals exact, which currency an item's price is in, and what a "unit price" means for an item sold by weight.

## Decision
**Cut the list to its essentials; keep the extras in `docs/content/product/backlog.md`.**
- **The list:** a name, an optional free-text store, a currency, items, members, and its totals. No lifecycle, budgets or categories. Owner and Member are the only roles, and they're computed, never stored: members change items, and only the owner renames, deletes, invites and removes people.
- **Access is checked in each handler** (no access service): it loads the list with `ShoppingListByIdSpecification`, answers 404 when the caller isn't on it (`RoleOf`), and 403 for an owner-only action (`IsOwnedBy`), with a message naming the action.
- **An item:** a name, an optional note, an optional `Quantity` (a value and a `MeasurementUnit`), an optional unit price, whether it's checked (with who and when), and its position.
- **Money is Fowler's `Money`:** an immutable amount always exact to its currency's ISO 4217 minor units, which refuses to add another currency. Precision and rounding come from the currency (halves away from zero, as receipts do), never a fixed 2. An amount that needs fractions of a minor unit would get its own type.
- **One price per item, the unit price:** the price of one unit of the item's measurement unit (per piece, kilogram, liter), as on a receipt. The line total is `UnitPrice.Times(quantity)`, a missing quantity counting as 1, rounded to the currency.
- **One currency per list,** chosen when the list is created and never changed; each item's price is checked against it (`EnsureCurrency`).
- **Storage:** `Quantity` and the unit price are EF Core complex types in the item's row, and the line total's amount is stored as `line_total` only so list summaries add it up in SQL; the domain computes it.
- **Ids:** lists, items and invitations use UUIDv7s the application makes (`ShoppingListId.New()`), so an item is complete before it's saved, and a client can make an item's id, which makes adding it twice add it once.
- **Limits:** 500 items and 50 members per list.

What `Money` and `Quantity` leave out on purpose (subtraction, comparison, conversion between currencies or units, formatting inside `Money`, banker's rounding) is listed in `TODO.md` with the feature that would bring each back.

## Consequences
- Fewer routes, states and rules: the domain, the API and the UI each became easier to follow, and the extras can return one at a time from the backlog with their own tests.
- Totals are exact and add up the same in the domain and in SQL.
- A list in the wrong currency can't be changed; it has to be recreated (backlog: changing a list's currency).
- Prices more precise than the currency (a per-gram price of 0.0349) can't be entered; that's a backlog item with its own type.
- Removing an Editor/Viewer split means everyone a list is shared with can change every item.
