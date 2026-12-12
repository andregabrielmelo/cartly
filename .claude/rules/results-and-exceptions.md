---
paths:
  - "backend/src/**"
---

# Result or exception?

Extends [AGENTS.md](../../AGENTS.md) §4 and the design principles ("Fail fast"); when they disagree, AGENTS.md wins. Decisions: ADR 009 (problem details), ADR 020 and 024 (concurrency), ADR 032 (domain exceptions), ADR 040 (results as union types). Background: [The domain toolkit](../../docs/content/stack/domain-toolkit.md).

## When this applies
Whenever code can fail: a validator, a value object, an aggregate method, a handler, a repository, an adapter.

## Decide by who made the mistake

| Situation | Tool | Where | HTTP |
|---|---|---|---|
| The request's shape is wrong: missing, too long, not a number, unknown unit | FastEndpoints `Validator<TRequest>` | Web, the endpoint's folder | 400, `errors` by field |
| A value from the outside breaks a value object's rule (negative price, too many decimals) | an `Invalid` error from `Create` (`<ValueObject>Errors`, next to it), passed on by the use case | Core value object, then UseCases | 400, `detail` and `code` |
| An aggregate's business rule refuses the action (list full, owner can't leave) | a sealed `DomainException` from the aggregate's `Exceptions/` folder | Core, thrown by the aggregate → `DomainExceptionMiddleware` | 409 (404 for the not-found exceptions the middleware lists (`ShoppingListItemNotFoundException`, `InvitationNotUsableException`)) |
| A rule the handler checks itself (too many open invitations, wrong email) | a ready-made `Error` on `<Aggregate>Errors` | UseCases handler | 409, 403, … |
| The resource doesn't exist, or the caller mustn't know it does | `<Aggregate>Errors.NotFound` (UseCases) | UseCases handler | 404 |
| The caller may see it but not do this | a `Forbidden` error on `<Aggregate>Errors` that names the action (`ShoppingListErrors.OwnerOnlyDelete`) | UseCases handler | 403 |
| No signed-in caller where one is needed | `AuthenticationErrors.NotSignedIn` | UseCases handler | 401 |
| A stale `If-Match` | `ConcurrencyErrors.StaleVersion` | UseCases handler | 412 |
| A dependency failed in a way the caller can retry | a `Result.Unavailable(description)`, logged first | UseCases handler | 503, generic detail |
| Something went wrong the caller can't fix | a `Result.Unexpected(description)`, logged first, or let the exception propagate | UseCases handler | 500, generic detail |
| A bug: a null that can't happen, a zero quantity reaching `Money.PerUnit` | `Guard.Against.*` (throws) | SharedKernel, Core, Infrastructure | 500 |
| Two writes raced | `ConcurrencyConflictException`, thrown by the repository's save | Infrastructure → `ConcurrencyConflictMiddleware` | 409 |
| A unique index refused a row | `UniqueConstraintViolationException`, thrown by the repository's save | Infrastructure; a use case catches it only to turn a rule the caller can break into a `Conflict` | 500 unless caught |

Rule of thumb: **anything a user can cause is an `Error` in a `Result`, except a rule an aggregate refuses, which is a `DomainException`; anything only a bug can cause is a `Guard`.**

## How to write each

**A rule an aggregate refuses** is a sealed exception, one per rule, in the aggregate's `Exceptions/` folder. It derives from `DomainException`. `DomainExceptionMiddleware` answers it with 409, or with 404 when it names something that isn't in the aggregate; those exceptions are listed by type in the middleware, so add a new one there. Its message is written for the user and kept in `DefaultMessage`:

`backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/Exceptions/TooManyItemsException.cs`:
```csharp
public sealed class TooManyItemsException : DomainException
{
    public const string DefaultMessage = "A list can't have more than 500 items.";
```

The method returns `void` and throws it (`throw new TooManyItemsException();`). Handlers call the method and never catch it; `Web/Middleware/DomainExceptionMiddleware` writes the problem details.

**Results are C# unions** in `SharedKernel/Results` (ADR 040): `Result<T>` is a `T` or an `Error`, `Result` is `Success` or an `Error`. An `Error` has a `Description` written for people and an `ErrorType` that decides the status; there are no error codes. Two errors are equal when both are. A value or an error converts to the result implicitly, so a handler just returns either.

**Errors a handler returns** are `public static readonly Error` fields on `<Aggregate>Errors` in UseCases, made with the factory for their type, and returned as is; an error that needs data (`AccountErrors.PasswordRejected(descriptions)`) is a method.

`backend/src/Cartly.UseCases/ShoppingLists/ShoppingListErrors.cs`:
```csharp
public static readonly Error NotFound = Result.NotFound(
    "This list doesn't exist or isn't shared with you."
);
```

Return it directly: `return ShoppingListErrors.NotFound;`, never a new `Error` with the same text.

**Make an error** with `Result`'s factory for its type: `Result.Invalid`, `Result.Unauthorized`, `Result.Forbidden`, `Result.NotFound`, `Result.Conflict`, `Result.PreconditionFailed`, `Result.Unavailable`, `Result.Unexpected`, each taking the description. A use case with nothing to return answers `Result.Success`.

**Value objects** return an `Invalid` error from their own `<ValueObject>Errors`, in the value object's folder (`Core/ValueObjects/Money/{Money.cs, MoneyErrors.cs}`):

`backend/src/Cartly.Core/ValueObjects/Money/Money.cs`:
```csharp
if (amount < 0)
{
    return MoneyErrors.Negative;
}
```

**The use case passes the error on:** check `IsSuccess`, return `Error` when it fails, and read the value with `GetValue()` (a union's own `Value` is an `object`):

`backend/src/Cartly.UseCases/ShoppingListItems/Add/AddShoppingListItemHandler.cs`:
```csharp
var created = Money.Create(command.UnitPrice.Value, list.Currency);
if (!created.IsSuccess)
{
    return created.Error;
}
unitPrice = created.GetValue();
```

Errors name no request field: the client gets the description as `detail` and the code as `code`. Only request validators answer with `errors` by field, so check what a client can fix in a form in the validator too.

**Infrastructure translates provider exceptions** into SharedKernel ones, so UseCases never sees EF Core or Npgsql:

`backend/src/Cartly.Infrastructure/Data/EntityFrameworkRepository.cs`:
```csharp
catch (DbUpdateConcurrencyException exception)
{
    throw new ConcurrencyConflictException(exception);
}
```

**Only `ResultExtensions` turns a `Result` into HTTP** (`ToOkResult`, `ToCreatedResult`, `ToNoContentResult`, `ToAcceptedResult`, `ToProblem`). An endpoint that answers one error its own way switches on the result and ends with `Error error => error.ToProblem()`:

`backend/src/Cartly.Web/Endpoints/Authentication/Register/RegisterEndpoint.cs`:
```csharp
return result switch
{
    UserId => TypedResults.Created("/users/me"),
    Error error => error.ToProblem(),
};
```

An identity failure goes through `IdentityResultExtensions.ToApplicationResult` or `ToError` (Infrastructure) first.

## Rules
- **Never throw for an expected outcome outside an aggregate's rules,** and never catch a `DomainException` (or any exception) to turn it into a `Result`.
- **Descriptions of `Invalid`, `Unauthorized`, `Forbidden`, `NotFound`, `Conflict` and `PreconditionFailed` errors reach the client** as the problem's `detail`: write descriptions for the user, in plain words, with no ids, SQL or type names. A message the frontend needs is added here, never mapped from a status in the frontend; a page decides by the status (and whether the 400 has `errors`), never by the text.
- **`Unexpected` and `Unavailable` show a generic detail;** log the cause in the handler before returning them, with ids only.
- **One error, one home:** each message is written once: an aggregate rule's in its exception's `DefaultMessage` (a handler's `<Aggregate>Errors` that checks the same rule reuses it), a handler's in `<Aggregate>Errors`, the account flows' in `UseCases/Authentication/AccountErrors`. Don't repeat the string.
- **Hide before refusing:** a resource the caller isn't on is `NotFound`, never `Forbidden`.
- **Guards are for programmer errors only,** never for user input; validators and `Result`s handle input.
- **Don't swallow exceptions.** No empty `catch`, no `catch (Exception)` that returns success. Rethrow with `throw;`, never `throw ex;` (CA2200 is an error).
- **Concurrency:** a save that loses a race throws, the middleware answers 409, and nothing retries (ADR 024). Don't catch `ConcurrencyConflictException` in a handler.
- **Endpoints never switch on `ErrorType`** or build a problem by hand; a switch on the result ends with `Error error => error.ToProblem()`.
- **Never return `default`** for a result: it holds no case, and every member (`IsSuccess`, `Error`, `GetValue()`) and every `To*Result` throws for it. Return a value, `Result.Success` or an `Error`.
- **A new `ErrorType` needs its status in `ToProblem`** in the same change: its switch has no discard arm, so a missing case is a build error (CS8509, ADR 040).

## Checklist
- [ ] Every failure a user can cause is an `Error` with a user-facing description, or, for an aggregate's rule, a `DomainException`.
- [ ] What a form can fix is checked by the request validator too, the only source of `errors.<field>`.
- [ ] Guards only where no input could reach them.
- [ ] Functional tests assert the status and the `detail` (or, for a validator's 400, the field); unit tests assert the error with `ShouldFailWith` ([testing](testing.md)).
