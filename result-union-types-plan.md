# Plan: replace Ardalis.Result with C# 15 union types

Status: **done** on `feature/result-union-types` (PR #86, into `develop`); recorded as ADR 040. Revised after the review: error codes removed (an `Error` is its message and type). The spike (commit `5a47447`) showed the union works in Cartly's pipeline. This plan replaces the earlier side-by-side plan: Ardalis.Result is removed completely, in one change. Source: Milan Jovanović, [Can C# 15 Union Types Replace the Result Pattern?](https://milanjovanovic.tech/blog/csharp-union-types-vs-result-pattern).

## Decisions

| Topic | Decision |
|---|---|
| Result types | In `SharedKernel/Results`, imported everywhere with `global using Cartly.SharedKernel.Results;`: `union Result(Success, Error)` and `union Result<T>(T, Error)` |
| `Error` | A `Description` for the user and an `ErrorType`, nothing else: **no error codes** (removed after the review, as unnecessary). Built only through `Result`'s factories, named for the type, which take only the message (`Result.Invalid("…")`, `Result.NotFound("…")`). It carries no request field and one message. Two errors are equal when their message and type are |
| Passing a failure on | Ardalis.Result's shape: `if (!created.IsSuccess) return created.Error;`, then `created.GetValue()`. A union's own `Value` is an `object` and can't be redeclared (CS0102, and a hand-written union needs an `object Value`, CS9386), so the typed value is a method. Success without a value is `Result.Success` |
| Caching | **No serializer factory.** `Result<T>` gets `[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]`, so System.Text.Json tells the value from an `Error` by property names. Probed: `UserDto`, a page of users and an `int` round-trip. `CachingBehavior` never stores an `Error` (`response is IUnion { Value: Error }`) |
| Web | `Extensions/ResultExtensions` (the name stays) holds `ToOkResult`, `ToCreatedResult`, `ToNoContentResult`, `ToAcceptedResult` and `ToProblem(this Error)`. `UnionResultExtensions` is gone |
| `ToProblem`'s switch | It has a discard arm, which throws for an `ErrorType` with no status. The `.editorconfig` change (CS8509 as error, CS8524 off) is **reverted** and becomes a `TODO.md` item to analyze |
| Error classes | Stay where develop keeps them, as `public static readonly Error` fields: `UserErrors`, `ShoppingListErrors`, `ListInvitationErrors`, `AccountErrors`, `ConcurrencyErrors`, plus a new `AuthenticationErrors` (401). Inline messages (`Result.Forbidden("Only the list's owner can …")`) move into them. each of Core's value objects gets its own `<ValueObject>Errors` in its folder (`ValueObjects/Money/{Money.cs, MoneyErrors.cs}`). Aggregates throw instead (`ListInvitation.Create`: `InvitationLifetimeOutOfRangeException`, `InvitationUsesOutOfRangeException`) |
| Field names | `ResultFields` and every `.ForField(...)` go. Domain and Identity validation errors become a 400 whose `detail` is the message, with no `errors` map. Request validators still answer with fields |
| Several messages | Each error joins its messages into one description: Identity's password rules, and `UpdateUser`'s missing phone parts |
| Bridge | `ArdalisResultBridge` is gone, because Core is ported too |
| Package | `Ardalis.Result` is removed from `Directory.Packages.props` and from Core, UseCases and Web, and the lock files are restored |
| Problem details | `ToProblem` writes the status and the error's description as `detail`, and nothing else: there is **no `code` extension** (it was added while porting, then removed with the codes). The reset-password page told a bad link from a refused password by `errors.code`; now a 400 without `errors` is the bad link, since the validator answers every password rule first (Identity has none of its own past the length). The OpenAPI document doesn't change |

## Steps (one change, since the two result types no longer live side by side)

1. **SharedKernel:** add `IsSuccess`, `Error`, `GetValue()`, `Result.Success` and the error factories to the unions, and the `[JsonUnion]` classifier. Delete `ResultExtensions.cs`.
2. **Core:** add a `<ValueObject>Errors` per value object (no error codes). Port `Money.Create`, `Quantity.Create`/`ConvertTo`/`Times` and `ExchangeRate.Create`; `ListInvitation.Create` throws. Switch the global using.
3. **UseCases:** port the error classes and every handler and port (`IIdentityService`). Delete `ResultFields`, `ArdalisResultBridge` and `ResultCacheSerializerFactory`.
4. **Infrastructure:** port `IdentityService`, `IdentityResultExtensions` (`ToError`/`ToApplicationResult`) and `SeedData`. Remove `.AddSerializerFactory<ResultCacheSerializerFactory>()`.
5. **Web:** replace `ResultExtensions` with the union version and delete `UnionResultExtensions`. Port the endpoints, `ShoppingListRecord`, `CachingBehavior`, `DomainExceptionMiddleware` and `ConcurrencyConflictMiddleware`.
6. **Tests:**
   - Add a small helper, `result.ShouldFailWith(UserErrors.NotFound)` (or an `ErrorType`) / `result.ShouldSucceed()`.
   - Port the unit, integration and architecture tests and `TestCaches`.
   - The functional tests that asserted `errors.<field>` for domain or Identity errors assert the `detail` instead.
7. **Remove the package** and restore the lock files. Revert the `.editorconfig` lines.
8. **`TODO.md`:** add an item about how to make a missing `ErrorType` in `ToProblem` fail the build.
9. **Docs:**
   - `.claude/rules/results-and-exceptions.md`, `AGENTS.md`, `CLAUDE.md`, the `docs/content` pages that quote Ardalis.Result, and an ADR (040, after the draft 039).
   - Then run `scripts/check-doc-snippets.py`.
10. **Verify:**
    - `dotnet build`, `csharpier check`, and the unit, integration, functional and architecture tests.
    - `scripts/export-openapi.sh`: `v1.json` must not change.

## The behavior change (domain validation errors lose their field)

These 400s now carry their message in `detail` and have no `errors.<field>`:

- **Change password:** a wrong current password, or a new password Identity rejects.
- **Reset password and confirm email:** a wrong or expired code.
- **Register:** a password Identity rejects.
- **Add or update an item:** a quantity or price the domain refuses, or a unit sent without a quantity.
- **Update a user:** a phone number missing a part.
- **Create an invitation:** a lifetime or a number of uses out of range is now an aggregate exception (409), behind the validator's 400.

Most of these are answered by the request validator first, which still names the field. The frontend already shows a 400 without `errors` through its `detail` (`fieldErrorsFrom` returns nothing, and `problemMessage` shows the message), except the reset-password page, which branched on `errors.code` and now treats a 400 without `errors` as the bad link. Six functional tests asserted a field and now assert the `detail`.

## Risks

| Risk | Mitigation |
|---|---|
| The structural classifier can't tell a cached value from an `Error` | It fails only if a cached DTO's root-level properties overlap `Description` and `Type`. `CachedResultRoundTrip` covers every cached query result, and `CachedResultShapes` refuses a cached value with either property |
| `ToProblem` meets an `ErrorType` with no status | Its discard arm throws (500). Making the compiler catch it is the `TODO.md` item |
| A large diff | It's mechanical. The unchanged OpenAPI document and the functional tests show the HTTP contract held, apart from the listed fields |
