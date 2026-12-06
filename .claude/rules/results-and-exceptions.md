---
paths:
  - "backend/src/**"
---

# Result or exception?

Extends [AGENTS.md](../../AGENTS.md) §4 and the design principles ("Fail fast"); when they disagree, AGENTS.md wins. Decisions: ADR 009 (problem details), ADR 020 and 024 (concurrency). Background: [The domain toolkit](../../docs/content/stack/domain-toolkit.md).

## When this applies
Whenever code can fail: a validator, a value object, an aggregate method, a handler, a repository, an adapter.

## Decide by who made the mistake

| Situation | Tool | Where | HTTP |
|---|---|---|---|
| The request's shape is wrong: missing, too long, not a number, unknown unit | FastEndpoints `Validator<TRequest>` | Web, the endpoint's folder | 400, `errors` by field |
| A value from the outside breaks a value object's rule (negative price, too many decimals) | `Result<T>.Invalid` from `Create`, named with `ResultFields.ForField` in the use case | Core value object, then UseCases | 400, `errors` by field |
| A business rule refuses the action (list full, owner can't leave) | a ready-made `Result` on `<Aggregate>Errors` | Core, returned by the aggregate or handler | 409 (`Conflict`), 404, … |
| The resource doesn't exist, or the caller mustn't know it does | `<Aggregate>Errors.NotFound` | UseCases handler | 404 |
| The caller may see it but not do this | `Result.Forbidden("Only the list's owner can …")` | UseCases handler | 403 |
| No signed-in caller where one is needed | `Result.Unauthorized()` | UseCases handler | 401 |
| A stale `If-Match` | `ConcurrencyResults.StaleVersion()` | UseCases handler | 412 |
| A dependency failed in a way the caller can retry | `Result.Unavailable()`, logged first | UseCases handler | 503, generic detail |
| Something went wrong the caller can't fix | `Result.Error()`, logged first, or let the exception propagate | UseCases handler | 500, generic detail |
| A bug: a null that can't happen, a zero quantity reaching `Money.PerUnit` | `Guard.Against.*` (throws) | SharedKernel, Core, Infrastructure | 500 |
| Two writes raced | `ConcurrencyConflictException`, thrown by the repository's save | Infrastructure → `ConcurrencyConflictMiddleware` | 409 |
| A unique index refused a row | `UniqueConstraintViolationException`, thrown by the repository's save | Infrastructure; a use case catches it only to turn a rule the caller can break into a `Conflict` | 500 unless caught |

Rule of thumb: **anything a user can cause is a `Result`; anything only a bug can cause throws.**

## How to write each

**Errors an aggregate reports** are `public static readonly Result` fields with their status and a message for the user, returned as is. Ardalis.Result converts one to any `Result<T>`.

`backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/Errors/ShoppingListErrors.cs`:
```csharp
public static readonly Result TooManyItems = Result.Conflict(
    "A list can't have more than 500 items."
);
```

Return it directly: `return ShoppingListErrors.TooManyItems;`, never `Result.Conflict(ShoppingListErrors.TooManyItems)` or a new string.

**Value objects** return `Invalid` with no field, because they don't know which input the value came from:

`backend/src/Cartly.Core/ValueObjects/Money.cs`:
```csharp
return Result<Money>.Invalid(
    new ValidationError { ErrorMessage = "An amount can't be negative." }
);
```

**The use case names the field,** so the frontend shows the message under the right control:

`backend/src/Cartly.UseCases/ShoppingLists/AddShoppingListItem/AddShoppingListItemHandler.cs`:
```csharp
var created = Money
    .Create(command.UnitPrice.Value, list.Currency)
    .ForField("unitPrice");
if (!created.IsSuccess)
{
    return created.Map();
}
```

**Infrastructure translates provider exceptions** into SharedKernel ones, so UseCases never sees EF Core or Npgsql:

`backend/src/Cartly.Infrastructure/Data/EntityFrameworkRepository.cs`:
```csharp
catch (DbUpdateConcurrencyException exception)
{
    throw new ConcurrencyConflictException(exception);
}
```

**Only `ResultExtensions` turns a `Result` into HTTP** (`ToOkResult`, `ToCreatedResult`, `ToNoContentResult`, `ToAcceptedResult`, `ToProblem`). An identity failure goes through `IdentityResultExtensions.ToApplicationResult` (Infrastructure) first.

## Rules
- **Never throw for an expected outcome,** and never catch an exception to turn it into a `Result` the code could have returned directly.
- **Messages of `Invalid`, `NotFound`, `Forbidden` and `Conflict` reach the client** as the problem's `detail`: write them for the user, in plain words, with no ids, SQL or type names. A message the frontend needs is added here, never mapped from a status in the frontend.
- **`Error` and `Unavailable` show a generic detail;** log the cause in the handler before returning them, with ids only.
- **One error message, one home:** an aggregate's in `<Aggregate>Errors`, the account flows' in `UseCases/Authentication/AccountErrors`. Don't repeat the string in a handler.
- **Hide before refusing:** a resource the caller isn't on is `NotFound`, never `Forbidden`.
- **Guards are for programmer errors only,** never for user input; validators and `Result`s handle input.
- **Don't swallow exceptions.** No empty `catch`, no `catch (Exception)` that returns success. Rethrow with `throw;`, never `throw ex;` (CA2200 is an error).
- **Concurrency:** a save that loses a race throws, the middleware answers 409, and nothing retries (ADR 024). Don't catch `ConcurrencyConflictException` in a handler.
- **Endpoints never `switch` on `ResultStatus`** or build a problem by hand.

## Checklist
- [ ] Every failure a user can cause is a `Result` with a user-facing message.
- [ ] Field-level failures are named with `ForField` and reach the client as `errors.<field>`.
- [ ] Guards only where no input could reach them.
- [ ] Functional tests assert the status and, for 400s, the field ([testing](testing.md)).
