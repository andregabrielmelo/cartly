---
title: "ADR 040: Results as C# union types"
weight: 400
---

# ADR 040: Results as C# union types

## Status
Accepted. Replaces Ardalis.Result. Amends [ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}}) (a use case's error is a `detail` and a `code`, never `errors` by field), [ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}}) (how a cached result round-trips) and [ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}}) (value objects return an `Error`, and no use case names a field).

## Context
Handlers, value objects and Identity's adapter returned [Ardalis.Result](https://github.com/ardalis/Result)'s `Result` and `Result<T>`. It worked, but:
- **A failure was a status plus loose strings.** `Result.NotFound("…")`, `Result.Invalid(new ValidationError { … })`: an error had no stable identity a test, an endpoint or a client could match. A test asserted `ResultStatus.NotFound` and compared message text.
- **Nothing made a caller look at the failure.** `result.Value` was readable on a failed result, and a missed `IsSuccess` check passed a default along.
- **The library brought its own vocabulary:** nine statuses (`Error` and `CriticalError` both 500), `ValidationError` with identifiers, severities and codes, a `PagedResult<T>` that clashed with Cartly's own, and `ResultFields.ForField` to rename validation errors after the fact.

C# 15 (.NET 11) has union types: `union Result<T>(T, Error)` is a struct that holds exactly one of its cases, converts implicitly from each, and is matched exhaustively with `switch`. A result type takes one line and no package ([Milan Jovanović, "C# union types vs the result pattern"](https://milanjovanovic.tech/blog/csharp-union-types-vs-result-pattern)).

Alternatives considered:
- **Keep Ardalis.Result.** It keeps the costs above.
- **A hand-written result class or a library (ErrorOr, FluentResults, OneOf).** Each is another dependency or another hand-maintained type, where the language now has the construct.
- **Exceptions for every failure.** [ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}}) already throws for an aggregate's rules; expected outcomes in handlers (not signed in, hidden, forbidden, a stale version) are better as values.

## Decision
**Results are C# unions in SharedKernel, and every error is a named value with a code.**
- **`SharedKernel/Results`:**
  - `union Result<T>(T, Error)` for a use case with a value, and `union Result(Success, Error)` for one without; `Result.Success` is the one success value. Both have `IsSuccess` and `Error`, and `Result<T>.GetValue()` returns the typed value (a union's own `Value` is an `object` and can't be redeclared), so code that continues on success reads as it did with Ardalis.Result: `if (!created.IsSuccess) return created.Error;`.
  - `Error` is a sealed record with a `Code`, a `Description` (one sentence for people) and an `ErrorType`, made by `Result`'s factory for its type (`Result.Invalid(code, description)`, `Result.NotFound(…)`, …), as Ardalis.Result's were. It has no request field.
  - `ErrorType` is `Invalid` (400), `Unauthorized` (401), `Forbidden` (403), `NotFound` (404), `Conflict` (409), `PreconditionFailed` (412), `Unavailable` (503) and `Unexpected` (500). The last two never show their description.
- **Codes are constants in `Core/Errors/ErrorCodes`** (`Area.What`: `ShoppingList.NotFound`), so an endpoint can match one in a `switch` arm and a test can assert it.
- **Errors are values on `<Aggregate>Errors`** in UseCases (`ShoppingListErrors.NotFound`, `ListInvitationErrors.WrongEmail`, `AccountErrors.InvalidCode`, `AuthenticationErrors.NotSignedIn`, `ConcurrencyErrors.StaleVersion`), and each of Core's value objects has its own next to it (`Core/ValueObjects/Money/MoneyErrors`). A handler returns one as is: `return ShoppingListErrors.NotFound;` converts to any `Result<T>`. An error that needs data (`AccountErrors.PasswordRejected(descriptions)`) is a method.
- **Web's `ResultExtensions` is still the only mapping to HTTP.** `ToOkResult`, `ToCreatedResult`, `ToNoContentResult` and `ToAcceptedResult` switch over the union, and `ToProblem(Error)` maps the type to the status, the description to `detail` and the code to a `code` extension member. An endpoint that answers one code its own way switches on the result itself and ends with `Error error => error.ToProblem()`. The middlewares use `ToProblem` too (`DomainExceptionMiddleware` with `Domain.NotFound` and `Domain.RuleRefused`).
- **Aggregates still throw** for their rules (ADR 032), including input they refuse: `ListInvitation.Create` throws `InvitationLifetimeOutOfRangeException` and `InvitationUsesOutOfRangeException` (409; the request validator answers the same input with a 400 first). Only value objects and handlers return errors.
- **No field names in errors.** A value object's or Identity's refusal is a 400 with a `detail` and a `code`; only request validation answers with `errors` by field. `ResultFields` and `ForField` are gone. A page that must tell two 400s apart reads `code` (the reset-password page and `Account.InvalidCode`), never the text.
- **Caching:** `Result<T>` carries `[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]`, so System.Text.Json tells a value from an `Error` by shape and HybridCache round-trips it with no serializer of our own. `CachingBehavior` never caches a result holding an `Error` (`IUnion { Value: Error }`).
- **Tests** use `tests/Shared/ResultAssertions`: `ShouldSucceed()` returns the value, `ShouldFail()` and `ShouldFailWith(type or error)` return the `Error`.

## Consequences
- **No result package.** Ardalis.Result is out of Core, UseCases and Web; `Ardalis.Result`'s `PagedResult<T>` clash is gone with it.
- **Every failure has a stable code,** asserted by tests and sent to clients; the description stays free to change.
- **The 400 contract changed for use case errors.** A wrong reset or confirmation code, a wrong current password, a refused password, an incomplete phone number and a quantity the item's unit refuses were `errors.<field>`; they are now `detail` (and `code`). The Angular forms show them as the page's message instead of under the field. If a form needs one under its control, add an optional field to `Error` then (TODO.md).
- **Several messages become one.** Identity's password rules are joined into one description; a phone number missing both parts is one error.
- **`ToProblem` checks its `ErrorType`s at run time.** A discard arm throws for a type without a status, and a `default(Result<T>)` (which holds no case) throws in `ToOkResult`/`ToCreatedResult`. Making a missing status a build error needs CS8509/CS8524 settings or another shape for `ErrorType`; that's open in TODO.md.
- **The language feature is new.** Unions need the .NET 11 SDK and C# 15; analyzers and tools that don't know them yet see a struct with an `object Value`.
