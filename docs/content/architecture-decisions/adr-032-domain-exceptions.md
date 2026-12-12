---
title: "ADR 032: Aggregates throw domain exceptions"
weight: 320
---

# ADR 032: Aggregates throw domain exceptions

## Status
Accepted. Amends [ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}}): aggregates no longer return its ready-made `Result`s for a refused rule; they throw. Amended by [ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}): Ardalis.Result is gone; value objects return an `Error` from their own `<ValueObject>Errors`, and no use case names a request field. Aggregates still throw, input they refuse included (`ListInvitation.Create`).

## Context
Each aggregate had an `Errors/` folder in Core (`ShoppingListErrors`, `ListInvitationErrors`, `UserErrors`) holding `public static readonly Result` values, and its methods returned them (`return ShoppingListErrors.TooManyItems;`). That approach had three costs:
- **Ardalis.Result ran through the whole domain.** Every refusable method returned `Result` even though nearly every call succeeds.
- **Callers had to check and pass on every call.** Each handler, the seed data and the tests wrote `var added = list.AddItem(...); if (!added.IsSuccess) return added;`, and a forgotten check silently dropped the refusal.
- **The domain owned HTTP decisions.** The aggregate chose `Conflict` or `NotFound` itself, through result statuses that exist for the API.

Alternatives considered:
- **Keep the `Result`s.** This works, but it keeps all three costs.
- **Throw, and have handlers catch each exception and return a `Result`.** Endpoints would still see only `Result`s, but every handler would need a `try`/`catch` per call, which is more ceremony than the checks it replaces.

## Decision
**An aggregate refuses a business rule by throwing a `DomainException`. Web turns it into problem details.**
- **SharedKernel holds the base.** `DomainException` (abstract) means the aggregate refused the action. There's one base, not one per status: which status a refusal gets is Web's decision.
- **Each rule gets its own sealed exception** in its aggregate's `Exceptions/` folder, such as `ShoppingListAggregate/Exceptions/TooManyItemsException`. The user-facing message is a `public const string DefaultMessage`, so each message has one home.
- **Methods that can be refused return `void`** and throw: `ShoppingList.AddItem`, `AddMember`, `RemoveMember`, `UpdateItem`, `SetItemChecked`, and `ListInvitation.Use`. Idempotent repeats still succeed quietly.
- **`Web/Middleware/DomainExceptionMiddleware`** answers the exceptions that name something not in the aggregate (`ShoppingListItemNotFoundException`, `InvitationNotUsableException`, matched by type) with 404 and any other `DomainException` with 409. A new not-found exception is added to that check. The exception's message becomes the `detail`, and the answer goes through `ResultExtensions.ToProblem`, so the body has the same shape as every other refusal. Nothing is logged, because these are expected outcomes. It works like `ConcurrencyConflictMiddleware` and is registered next to it.
- **Handlers keep returning `Result`s** for what the use case decides: who is calling (401), hiding (404), refusing an action (403), `If-Match` (412). The ready-made values live in UseCases, keeping the `<Aggregate>Errors` naming: `UseCases/ShoppingLists/ShoppingListErrors`, `UseCases/Invitations/ListInvitationErrors`, `UseCases/Users/UserErrors`. `ConcurrencyResults` became `ConcurrencyErrors` to match. When a handler checks a rule first (an item exists, an invitation is still open), its error reuses the exception's `DefaultMessage`.
- **Value objects and factories still return `Result<T>.Invalid`.** `Money.Create`, `Quantity.Create` and `ListInvitation.Create` refuse input the client typed, and the use case names the request field with `ResultFields.ForField`, so the 400 lands under the right control. An exception would lose that field.

## Consequences
- **Aggregate methods read as the rule.** Callers just call them: no result check is left to forget, and the domain no longer chooses HTTP statuses.
- **The HTTP contract is unchanged.** A full list, a full membership and the owner leaving are still 409 with the same `detail`, and the OpenAPI document and the frontend don't change. `DomainExceptionMiddlewareInvoke` (functional) pins the mapping.
- **"Never throw for an expected outcome" now has one exception:** a business rule refused inside an aggregate. Everything else a user can cause is still a `Result`, and a programming error is still a `Guard`.
- **A refusal is now an exception** with its stack trace. These are rare (a list hitting 500 items), so the cost doesn't matter, but a hot loop should check first (`list.Items.Count < ShoppingList.MaxItems`) rather than catch.
- **Code outside a request must expect the throw.** The seed data and the tests call the methods directly and see the exception if a rule is broken; nothing catches it on their behalf.
