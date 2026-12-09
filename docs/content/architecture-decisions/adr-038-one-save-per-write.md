---
title: "ADR 038: One save per write, and versions raised on save"
weight: 380
---

# ADR 038: One save per write, and versions raised on save

## Status
Accepted. Recorded after the fact; decided on 2026-11-29. Supersedes in part [ADR 020]({{< relref "architecture-decisions/adr-020-optimistic-concurrency-xmin-etags" >}}) (the item writes' retries) and [ADR 024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}}) (the retries, and the aggregate raising its own version). Their ETags, optional `If-Match` (412) and 409 for a lost race stand.

## Context
ADR 020 retried item writes that lost a race: reload the list, apply the change again, save, up to three times. ADR 024 moved the version into the aggregate, which raised it in each of its methods (`IncreaseVersion()`). Both had costs:
- **Retries were a second write path.** Item writes went through `ConcurrencyRetry`, `ItemWrite` and `IPersistenceSession.DiscardChanges`, while the list's PATCH and DELETE, members and invitations saved once. Two people's changes could be merged without either seeing the other's, and each path needed its own tests.
- **Raising the version by hand could be forgotten.** A new aggregate method that didn't call `IncreaseVersion()` would save a change under the old version, and a no-op repeat had to be careful not to call it.

## Decision
- **Every write saves once.** A save that loses a race throws `ConcurrencyConflictException`, which `ConcurrencyConflictMiddleware` answers with 409. Nothing retries: the client reloads and decides with fresh data, the resolution EF Core's concurrency documentation starts with. The list page does it by itself.
- **Infrastructure raises the version.** An aggregate implements `IHasOptimisticLock` (SharedKernel: `int Version { get; }`, starting at 1, with a private setter), and `OptimisticLockInterceptor` sets it to its original value plus one on every save that changes the aggregate: its own row, or only a child inside it (`AggregateEntries.RootsChangedThroughChildren`). A save that changes nothing EF can see, such as an idempotent repeat, leaves it. The domain never changes it.
- **EF checks it:** the configuration marks `Version` as `IsConcurrencyToken()`, so it's in the root row's `UPDATE` and `DELETE`, and `OptimisticLockEntitiesUseTheirVersionAsConcurrencyToken` checks that every `IHasOptimisticLock` entity is configured so.
- **412 and 409 stay distinct:** a stale `If-Match` is the handler's 412 (`ConcurrencyErrors.StaleVersion`), checked before any change; a race lost at save time is the middleware's 409.

## Consequences
- One path for every write, and nothing is ever saved over another person's change.
- Two people checking different items at the same moment: one may get 409 and has to check again. Cartly accepts that for a shopping list.
- A new aggregate gets versioning by implementing the interface and configuring the token, with no code in its methods.
- The interceptor must stay registered after `TimestampInterceptor` and before `EventDispatchInterceptor`; `OptimisticLockInterceptorSavingChanges` (integration) covers it.
