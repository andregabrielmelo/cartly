---
title: "ADR 020: Optimistic concurrency for shopping lists with xmin and ETags"
weight: 200
---

# ADR 020: Optimistic concurrency for shopping lists with xmin and ETags

## Status
Accepted, with parts superseded. Its version mechanism by [ADR 024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}}) and then [ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}}): the version is an `int` on `IHasOptimisticLock` that `OptimisticLockInterceptor` raises on save, not `xmin`. Its retries by [ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}}): every write saves once, and a lost race is a 409 from `ConcurrencyConflictMiddleware`; "Item intents retry" and "A helper, not a pipeline behavior" below no longer apply. Its lifecycle by [ADR 037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}): `If-Match` applies to the list's PATCH and DELETE. The strong ETags, the optional `If-Match` (412) and the 409 for a lost race stand.

## Context
A shopping list is edited from more than one place: two tabs now, and two phones in the store once lists are shared. Two writes that race must never silently undo each other. The simple template has no concurrency support; the full template has `xmin` row versions, ETags and a retry behavior. Copying all of it (a version per item, a required `If-Match` answering 428) is more than one owner editing a list needs.

Writes fall into two kinds. Item intents (add an item with its id, check, uncheck, remove, move, edit a field) are safe to apply again on fresh data: two people checking different items should both succeed. Decisions about the whole list (rename, budget, currency, complete, reopen, archive, delete) are made against what the user saw, so applying one to a list that changed since could be wrong.

## Decision
- **One version for the whole aggregate: the list row's Postgres `xmin`**, mapped as `ShoppingList.Version` with `IsRowVersion()`. `ShoppingList` implements `IHasTimestamps` (SharedKernel), declaring `CreatedAtUtc`/`UpdatedAtUtc` with private setters, and Infrastructure's `TimestampInterceptor` sets its timestamps before each save. When anything in the aggregate changes, even only an item or a member, the interceptor moves the list's `UpdatedAtUtc` forward, strictly increasing (at least a microsecond later, even when the clock hasn't moved), so the list's row is updated in the same save. It finds the root by following the child's foreign key to a principal that navigates to it (`ShoppingList.Items`, `Members`), so a reference to another aggregate (a member's user, an invitation's list) never touches it. The aggregate's methods don't set timestamps themselves. EF adds `WHERE xmin = @loaded` to that update, so any two racing writes are detected, including "complete" racing "check an item". Items have no version of their own.
- **Reads and writes send the version as a strong `ETag`** (`"123"`), and every write returns the whole list, which the client uses as its new state.
- **List metadata and lifecycle honor an optional `If-Match`.** The handler compares it with the loaded version (`UseCases/Concurrency/ConcurrencyResults.Matches`); a stale one returns an `Error` carrying `ConcurrencyResults.PreconditionFailed`, which `ResultExtensions` maps to **412**. A race between loading and saving is a **409**: the `ConcurrencyConflictException` from the save goes to `ConcurrencyConflictMiddleware`, with no retry. A weak or malformed `If-Match` never matches; `*` or no header means no precondition. No 428: a client that sends no `If-Match` accepts last-writer-wins on that request.
- **Item intents retry.** They run through `ConcurrencyRetry.RunAsync` (`UseCases/Concurrency`): on a `ConcurrencyConflictException` from the save, `IPersistenceSession.DiscardChanges()` (Infrastructure: `ChangeTracker.Clear()`) forgets what was loaded, and the intent runs again on fresh data, up to 3 times, then 409. They're written to be idempotent: adding an item with its id twice adds it once, check and uncheck are absolute, removing an item that's gone succeeds. Item edits are PATCHes that change only the fields sent, so two people editing different fields of one item don't overwrite each other.
- **A helper, not a pipeline behavior.** Handlers call `ConcurrencyRetry` explicitly, so it's visible which writes retry, and a generic behavior wouldn't need to build a 409 for an unknown result type.

## Consequences
- Every list response carries its version; clients send it back on decisions about the list, and the frontend refetches and says "the list changed" on 409 or 412.
- Unrelated item changes on one list are serialized through the list row; with a handful of people per list that costs at most a retry.
- Per-item ETags and a required `If-Match` can be added later (with real-time updates) without changing the stored data.
- `xmin` is a system column: migrations don't create it, and raw SQL that materializes a `ShoppingList` must select it.
