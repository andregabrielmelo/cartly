---
title: "ADR 024: Application-managed aggregate versions"
weight: 240
---

# ADR 024: Application-managed aggregate versions

## Status
Accepted. It replaces how ADR 020 keeps the aggregate's version (Postgres `xmin`, written through `TimestampInterceptor`). The rest of ADR 020 stands: strong ETags, the optional `If-Match` (412), lost races as 409, and the item intents' retries.

**Update (`IOptimisticLock`):** the marker below is now `IOptimisticLock`, and it defines the increment too: `int Version { get; }` and `void IncreaseVersion()`, which each aggregate implements (`Version++`) and its own methods call after each real change, as `MarkUpdated()` did. It replaces the read-only `IVersioned` and the private `MarkUpdated()`; the rules below are otherwise unchanged.

**Update (no retries):** a save that loses a race is no longer retried anywhere. `ConcurrencyRetry` (and `IPersistenceSession.DiscardChanges`, `ItemWrite`) are gone: item writes, removing or leaving a member and accepting an invitation save once, like the list's PATCH and DELETE, and a lost race is the `ConcurrencyConflictException` that `ConcurrencyConflictMiddleware` answers with 409. One path for every write; the client reloads and decides with fresh data, the resolution EF Core's [concurrency docs](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) start with ("tell the user to reload"). Of two people checking different items at the same moment, one may get 409 and check again; nothing is ever saved over another write.

**Update (an interceptor):** the version is now raised by Infrastructure's `OptimisticLockInterceptor`, not by the aggregate, as EF Core's concurrency docs suggest for application-managed tokens. The marker is `IHasOptimisticLock` (`int Version { get; }` only, like `IHasTimestamps`), and `IncreaseVersion()`/`MarkUpdated()` are gone. On every save, the interceptor sets each changed `IHasOptimisticLock` entity's version to its original value plus one: one whose own row is modified, or one changed only through an entity inside it, found by following a child's foreign key to the root that navigates to it (`AggregateEntries`, shared with `TimestampInterceptor`). It doesn't depend on `UpdatedAtUtc`, so a frozen clock can't hide a change. A change EF can't see (an idempotent repeat) raises nothing, as before, and there's no call left to forget, so the per-method unit tests are replaced by the interceptor's integration tests (`OptimisticLockInterceptorSavingChanges`).

## Context
ADR 020 used the list row's `xmin` as the version of the whole aggregate. A change to only an item or a member doesn't write the list's row, so `TimestampInterceptor` also moved the list's `UpdatedAtUtc` forward, strictly increasing so the row changed even under a frozen clock. The list's row then got a new `xmin`, and EF's check on it caught a race on any part of the aggregate.

That worked, but concurrency was a side effect of keeping timestamps:
1. an item changes;
2. the interceptor finds the root through the item's foreign key;
3. it moves the root's timestamp;
4. Postgres changes `xmin`;
5. EF detects the conflict.

Nothing in the domain said the aggregate has a version, or that a child change must change it. `xmin` is also Postgres-only, and raw SQL had to select a system column.

Kamil Grzybek's [Handling concurrency – Aggregate Pattern and EF Core](https://www.kamilgrzybek.com/blog/posts/handling-concurrency-aggregate-pattern-ef-core) ([sample](https://github.com/kgrzybek/efcore-concurrency-handling)) keeps an `int` version on the root, mapped with `IsConcurrencyToken()`, and increases it whenever the aggregate changes. EF Core's [concurrency docs](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) call this an application-managed concurrency token: the application must change it on every update, and EF adds `WHERE version = @original` to the root's `UPDATE` and `DELETE`.

## Decision
- **An aggregate with a version implements `IVersioned`** (SharedKernel). It's a read-only marker, `int Version { get; }`, used by `ConcurrencyResults.Matches` for `If-Match`.
- **The aggregate owns its version:**
  - `public int Version { get; private set; } = 1;`
  - a private `MarkUpdated() => Version++`.
  - Nothing outside the aggregate can change it.
- **Every method that changes the aggregate calls `MarkUpdated()`, and only when something actually changed:**
  - `ShoppingList`: rename, store, add, edit, check, uncheck and remove an item, add and remove a member;
  - `ListInvitation`: a use, and the first revocation.
  - An idempotent repeat (an item id already there, checking a checked item, someone already on the list, revoking twice) and a refused change leave the version alone.
- **The configuration marks it `IsConcurrencyToken()`.** Implementing `IVersioned` doesn't configure EF, so the integration test `VersionedEntitiesUseTheirVersionAsConcurrencyToken` checks every `IVersioned` entity in the model.
- **Several changes before one save may increase the version several times.** A version is an opaque token, not a count of saves; a client only needs to know whether its copy is current.
- **`TimestampInterceptor` is unchanged and only keeps timestamps.** It still moves the root's `UpdatedAtUtc` when a child changes, since that's when the aggregate last changed.
- **Lists and invitations only.** `User` has no version, because nothing needs one yet.

## Alternatives considered
- **Keep `xmin`.** It works, but stays implicit and Postgres-only, as described above.
- **A `VersionedAggregateRoot` base class.** It would share one property and one line of behavior between two aggregates, at the cost of another level of inheritance. If many aggregates come to need versions, it can be extracted then.
- **Kamil's domain-event variant.** Each change raises an event, and the version goes up once per save for aggregates with events, for example an `EntityUpdatedDomainEvent` handled just before `SaveChanges`. Rejected:
  - that event carries no business meaning;
  - it needs a second, before-save dispatch phase;
  - its handler would change the entity after EF's first change detection;
  - one increment per save isn't a requirement.

## Consequences
- **Concurrency is visible in the domain.** `UpdatedAtUtc` means when the aggregate last changed, and `Version` means its concurrency version.
- **The race is caught in the database.** A change to only an item still writes the root's row (`SET version = @new WHERE id = @id AND version = @old`), so two writes that race on any part of the aggregate conflict: `ConcurrencyConflictException`, then 409.
- **A method that forgets `MarkUpdated()` could lose a race silently.** `ShoppingListVersion` and `ListInvitationVersion` (unit tests) cover every changing method and its no-op cases. A new method needs a test there.
- **ETags are small integers** (`"1"`, `"2"`, …). `EntityTags.Unmatchable` is 0, since versions start at 1.
- **The `AppManagedAggregateVersions` migration** adds `version` to `shopping_lists` and `list_invitations`, with existing rows at 1. Raw SQL selects `version`, an ordinary column.
