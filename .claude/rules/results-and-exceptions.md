---
paths:
  - "backend/src/**"
---

# Result or exception?

Extends [AGENTS.md](../../AGENTS.md) §4 and the design principles ("Fail fast"); when they disagree, AGENTS.md wins. Decisions: ADR 009 (problem details), ADR 020 and 024 (concurrency), ADR 032 (domain exceptions). Background: [The domain toolkit](../../docs/content/stack/domain-toolkit.md).

## When this applies
Whenever code can fail: a validator, a value object, an aggregate method, a handler, a repository, an adapter.

## Decide by who made the mistake

| Situation | Tool | Where | HTTP |
|---|---|---|---|
| The request's shape is wrong: missing, too long, not a number, unknown unit | FastEndpoints `Validator<TRequest>` | Web, the endpoint's folder | 400, `errors` by field |
| A value from the outside breaks a value object's rule (negative price, too many decimals) | `Result<T>.Invalid` from `Create`, with an error code and no field | Core value object, then UseCases | 400, `codes` by error code (the client ties a code to its field) |
| An aggregate's business rule refuses the action (list full, owner can't leave) | a sealed `DomainException` from the aggregate's `Exceptions/` folder | Core, thrown by the aggregate → `DomainExceptionMiddleware` | 409 (404 for the not-found exceptions the middleware lists (`ShoppingListItemNotFoundException`, `InvitationNotUsableException`)) |
| A rule the handler checks itself (too many open invitations, wrong email) | a ready-made `Result` on `<Aggregate>Errors` | UseCases handler | 409, 403, … |
| The resource doesn't exist, or the caller mustn't know it does | `<Aggregate>Errors.NotFound` (UseCases) | UseCases handler | 404 |
| The caller may see it but not do this | `Result.Forbidden("Only the list's owner can …")` | UseCases handler | 403 |
| No signed-in caller where one is needed | `Result.Unauthorized()` | UseCases handler | 401 |
| A stale `If-Match` | `ConcurrencyErrors.StaleVersion()` | UseCases handler | 412 |
| A dependency failed in a way the caller can retry | `Result.Unavailable()`, logged first | UseCases handler | 503, generic detail |
| Something went wrong the caller can't fix | `Result.Error()`, logged first, or let the exception propagate | UseCases handler | 500, generic detail |
| A bug: a null that can't happen, a zero quantity reaching `Money.PerUnit` | `Guard.Against.*` (throws) | SharedKernel, Core, Infrastructure | 500 |
| Two writes raced | `ConcurrencyConflictException`, thrown by the repository's save | Infrastructure → `ConcurrencyConflictMiddleware` | 409 |
| A unique index refused a row | `UniqueConstraintViolationException`, thrown by the repository's save | Infrastructure; a use case catches it only to turn a rule the caller can break into a `Conflict` | 500 unless caught |

Rule of thumb: **anything a user can cause is a `Result`, except a rule an aggregate refuses, which is a `DomainException`; anything only a bug can cause is a `Guard`.**

## How to write each

**A rule an aggregate refuses** is a sealed exception, one per rule, in the aggregate's `Exceptions/` folder. It derives from `DomainException`. `DomainExceptionMiddleware` answers it with 409, or with 404 when it names something that isn't in the aggregate; those exceptions are listed by type in the middleware, so add a new one there. Its message is written for the user and kept in `DefaultMessage`:

`backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/Exceptions/TooManyItemsException.cs`:
```csharp
public sealed class TooManyItemsException : DomainException
{
    public const string DefaultMessage = "A list can't have more than 500 items.";
```

The method returns `void` and throws it (`throw new TooManyItemsException();`). Handlers call the method and never catch it; `Web/Middleware/DomainExceptionMiddleware` writes the problem details.

**Errors a handler returns** are `public static readonly Result` fields on `<Aggregate>Errors` in UseCases, with their status and message, returned as is. Ardalis.Result converts one to any `Result<T>`.

`backend/src/Cartly.UseCases/ShoppingLists/ShoppingListErrors.cs`:
```csharp
public static readonly Result NotFound = Result.NotFound(
    "This list doesn't exist or isn't shared with you."
);
```

Return it directly: `return ShoppingListErrors.NotFound;`, never `Result.NotFound(ShoppingListErrors.NotFound)` or a new string.

**Value objects** return `Invalid` with an error code and no field, because they don't know which input the value came from:

`backend/src/Cartly.Core/ValueObjects/Money.cs`:
```csharp
return Result<Money>.Invalid(
    new ValidationError
    {
        ErrorCode = MoneyErrors.Negative,
        ErrorMessage = "An amount can't be negative.",
    }
);
```

**Value objects return a code, never a field,** and the frontend shows the message under the right control by tying the code to it:

`backend/src/Cartly.UseCases/ShoppingLists/AddShoppingListItem/AddShoppingListItemHandler.cs`:
```csharp
var created = Money.Create(command.UnitPrice.Value, list.Currency);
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
- **Never throw for an expected outcome outside an aggregate's rules,** and never catch a `DomainException` (or any exception) to turn it into a `Result`.
- **Messages of `Invalid`, `NotFound`, `Forbidden` and `Conflict` reach the client** as the problem's `detail`: write them for the user, in plain words, with no ids, SQL or type names. A message the frontend needs is added here, never mapped from a status in the frontend.
- **`Error` and `Unavailable` show a generic detail;** log the cause in the handler before returning them, with ids only.
- **One error message, one home:** an aggregate rule's in its exception's `DefaultMessage` (a handler's `<Aggregate>Errors` that checks the same rule reuses it), a handler's in `<Aggregate>Errors`, the account flows' in `UseCases/Authentication/AccountErrors`. Don't repeat the string.
- **Hide before refusing:** a resource the caller isn't on is `NotFound`, never `Forbidden`.
- **Guards are for programmer errors only,** never for user input; validators and `Result`s handle input.
- **Don't swallow exceptions.** No empty `catch`, no `catch (Exception)` that returns success. Rethrow with `throw;`, never `throw ex;` (CA2200 is an error).
- **Concurrency:** a save that loses a race throws, the middleware answers 409, and nothing retries (ADR 024). Don't catch `ConcurrencyConflictException` in a handler.
- **Endpoints never `switch` on `ResultStatus`** or build a problem by hand.

## Checklist
- [ ] Every failure a user can cause is a `Result` or, for an aggregate's rule, a `DomainException`, with a user-facing message.
- [ ] Failures from value objects and Infrastructure carry an error code and no field, and reach the client in `codes`; add the code to the frontend's `ErrorCode` and tie it to the form field.
- [ ] Guards only where no input could reach them.
- [ ] Functional tests assert the status and, for 400s, the field ([testing](testing.md)).
