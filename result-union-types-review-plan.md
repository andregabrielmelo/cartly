# Plan: act on the review of PR #86 (results as C# 15 unions)

Status: **in progress.** Error codes were removed afterwards, so the `code` parts below (item 5's mapping, the `code` written by `ToProblem`) no longer apply. Done: items 1, 2, 3, 4 (option A), 6, 7 and the docs of 8. Open: item 5 (field feedback) and item 1's optional nullable-as-errors; the PR description. Follows [result-union-types-plan.md](result-union-types-plan.md) and ADR 040. The review approves the direction (8.5/10) and asks for fixes before merging. Each point below was checked against the code on `feature/result-union-types` (`ac6f5d7`).

## What the review gets right, and what it misses

| Review point | Checked | Verdict |
|---|---|---|
| `default(Result)` / `default(Result<T>)` is an invalid state, and `[MemberNotNullWhen(false, nameof(Error))]` on `IsSuccess` lies for it | `default(Result<T>).IsSuccess` is `false` and `.Error` is `null`, so `if (!r.IsSuccess) return r.Error;` turns an empty result into another empty result with no warning | **Fix (P0)** |
| `ToNoContentResult` / `ToAcceptedResult` don't handle the default state | Probed: a default `Result` in their switch throws `SwitchExpressionException`, so it's a 500, not silent, but with a confusing message. The generic ones throw `EmptyResult()` | **Fix (P0)**, for consistency |
| A new `ErrorType` without an HTTP status is found only at run time | Partly: `ResultExtensionsToProblem.CoversEveryErrorType` already fails `dotnet test` (and CI) when a member has no row, but the build passes | **Fix (P1)**, the TODO.md item |
| The structural JSON classifier is ambiguous for a DTO shaped like `Error` | True; only round-trip tests guard it today, and nothing stops a new cached DTO | **Guard with a test (P2)** |
| Use-case 400s lost their field (a UX regression) | True for the current password, a refused password, an incomplete phone number and an item's quantity on update; documented in ADR 040 | **Restore field feedback (P1)**, without `ResultFields` |
| `NotCachedException` uses exceptions as control flow, and its TODO is stale | It predates this PR (it's on `develop`). It's the only way to stop HybridCache storing a factory result | **Keep, document, test (P2)** |
| C# 15 tooling support | **Confirmed by CI:** the PR's `CodeQL` check fails with 2 `cs/coalesce-of-identical-expressions` errors in `tests/Shared/ResultAssertions.cs` (lines 31 and 37) because CodeQL misreads the union's `Error ?? …`, plus 1 `cs/local-not-disposed` warning in `ShoppingListItemsPost.cs:139` | **Fix (P0)**, since it fails a check |
| Add `IsFailure` | Not needed once `IsSuccess` is truthful (below), and you chose the `if (!x.IsSuccess)` style | **Decline** |
| "Don't describe the migration as behavior-preserving" | ADR 040 already lists the contract change; the **PR description** still describes only the spike | **Update the PR description (P2)** |

The review's snippets show `ErrorCodes.ShoppingList.NotFound` (nested classes). Error codes have since been removed altogether.

## P0: correctness and the failing check

### 1. Make the empty result impossible to mistake for a failure

Keep both unions as structs (the `union` keyword, no allocation) and make every member **throw on the empty state** rather than answer for it. Then `[MemberNotNullWhen(false, nameof(Error))]` is true for every value it can return.

```csharp
public bool IsSuccess => Value switch
{
    Results.Error => false,
    null => throw Empty(),
    _ => true,
};

public Error? Error => Value switch
{
    Results.Error error => error,
    null => throw Empty(),
    _ => null,
};

private static InvalidOperationException Empty() =>
    new("The result is empty (default): return a value, Result.Success or an Error.");
```

`GetValue()` already throws for it. The same goes for `Result`.

- **Web:** add `null => throw EmptyResult()` to `ToNoContentResult` and `ToAcceptedResult`, so all four mappings fail the same way.
- **Tests,** in `Cartly.UnitTests/SharedKernel/ResultEmpty.cs`:
  - `default(Result).IsSuccess`, `.Error`, and `default(Result<int>).IsSuccess`, `.Error`, `.GetValue()` all throw `InvalidOperationException`.
  - A handler can't pass one on: `if (!r.IsSuccess) return r.Error;` on a default throws instead of returning.
- **Tests,** functional (`ResultExtensionsToProblem`): each of the four `To*Result` throws for a default result.
- **Alternative considered:** a class-based custom union (`[Union] sealed class Result<T> : IUnion` with a non-null `object Value`). The probe compiles, keeps the implicit conversions and exhaustive switches, and has no default state at all; nullable analysis guards `null`. It costs an allocation per result and about 20 hand-written lines per type instead of `union`. Keep it in reserve in case the throwing members prove awkward.
- **Optional:** `<WarningsAsErrors>nullable</WarningsAsErrors>` in `Directory.Build.props`, so `return x.Error;` without the `IsSuccess` check fails the build, not just warns. It's wider than this change, so decide separately.

### 2. Clear the CodeQL check

- `ResultAssertions.ShouldFail`: replace `result.Error ?? throw …` with `if (result.IsSuccess) throw …; return result.Error;`. That also reads the way the code now does.
- `ShoppingListItemsPost.cs:139`: dispose the `StringContent` (`using var content = …`).
- Push, and confirm the `CodeQL` check passes on PR #86.

### 3. Fix the stale line in CLAUDE.md

The SharedKernel bullet still says "with `TryGetValue` for code that continues on success". Change it to "`IsSuccess`, `Error` and `GetValue()`, `Result.Success`, and the error factories on `Result`".

## P1: maintainability and UX

### 4. Make a missing `ErrorType` status a build error

This resolves the TODO.md item "Make `ToProblem` fail the build…". Options, in order of preference:

| Option | Change | Trade-off |
|---|---|---|
| **A (recommended)** | Remove `ToProblem`'s discard arm. `<WarningsAsErrors>$(WarningsAsErrors);CS8509</WarningsAsErrors>` in `Cartly.Web.csproj` (every non-exhaustive switch in Web becomes an error). A **file-scoped** `.editorconfig` section, `[src/Cartly.Web/Extensions/ResultExtensions.cs]`, sets `dotnet_diagnostic.CS8524.severity = none`, with a comment saying why | Scoped to Web and one file, unlike the spike's global change. CS8524 (an unnamed enum value such as `(ErrorType)42`) can only come from a cast, which nothing does |
| B | Make `ErrorType` a union of marker records (`union ErrorType(Invalid, NotFound, …)`). Probed: a missing case gives CS8509 and no CS8524 | No `.editorconfig` at all, but `ErrorType.NotFound` becomes a type, which touches every `ShouldFailWith(ErrorType.X)` and the `Error` record |
| C | Keep the discard arm and rely on `CoversEveryErrorType` | No change; CI catches it, but the build doesn't |

Keep `CoversEveryErrorType` with either A or B: it also checks each status (and, since the codes went, that no `code` is written).

### 5. Restore field-level feedback without `ResultFields`

**Superseded in part:** error codes are gone (an `Error` is only its message and type), so the frontend can't map a code to a field, which was the recommended option. What's left:

| Error | Page | Field | Can the validator check it? |
|---|---|---|---|
| `AccountErrors.CurrentPasswordIncorrect` | change password | `currentPassword` | No (needs the hash) |
| `AccountErrors.PasswordRejected` | register, change password, reset password | the new password | Practically always: Identity has no rule past the length, which the validators check |
| `UserErrors.PhoneNumberIncomplete` | profile, user edit | the phone fields | No (merges with the stored number) |
| `ShoppingListErrors.ItemNeedsQuantity`, `QuantityErrors.*` | item dialog, update | `quantity` | Only when the unit is in the request (already done) |
| `MoneyErrors.*` | item dialog | `unitPrice` | Already done; the domain is the backstop |
| `AccountErrors.InvalidCode` | reset password, confirm email | none: the page's invalid-link state, shown for a 400 without `errors` | — |

Options: keep these as page-level messages (today, the `detail`), or add an optional `Field` to `Error`, written as `errors.<field>` by `ToProblem`, which puts the request's field names back in UseCases (what `ForField` did). Decide when a form needs it.

## P2: guards and documentation

### 6. Caching behavior tests, and the TODO

- `CachingBehavior`: replace the TODO with a comment explaining why. HybridCache stores whatever the factory returns, so throwing is the only way not to store an error. Every caller joined to that fetch gets the same uncached response.
- New functional class `Caching/CachingBehaviorHandle`: build the behavior with the host's `HybridCache` and a `next` delegate that counts calls. Cover:
  - a miss runs the handler and a hit doesn't;
  - an error is returned and not stored, and the next call runs the handler again;
  - concurrent callers joined to a failing fetch all get the same error from one handler call.

### 7. Guard the cached shapes

- A unit test, `UseCases/Caching/CachedResultShapes`, finds every `ICacheable` query by reflection, takes the `T` of its `Result<T>`, and fails if `T` has a public property named `Description` or `Type` (`Code` too, before the codes went). Those are the names the structural classifier matches to `Error`. A future DTO that needs one gets renamed, or the test's message points at ADR 017.
- ADR 017 and `docs/content/stack/hybridcache-and-redis.md` gain one line stating the rule.

### 8. Documentation and the PR

- ADR 040, Consequences: the empty state now throws; `ErrorType` exhaustiveness (per the option chosen in 4); field feedback per 5; C# 15 tooling, citing the CodeQL misread as evidence.
- TODO.md: close the `ToProblem` item and the field-errors "Revisit" note, pointing to this plan.
- PR #86 description: rewrite it for the whole migration (Ardalis.Result removed, `Result` factories, the 400 contract change and its frontend handling, the review fixes).
- Tooling: check the IDEs you use (Rider, C# Dev Kit) on `union` for highlighting, navigation and debugger display of `Value`, and note any gap in ADR 040.

## Commits (each builds and passes)

1. `fix(backend): refuse empty results instead of passing them on` (1)
2. `test(backend): clear the CodeQL alerts in the result assertions` (2)
3. `refactor(backend): make a missing ErrorType status a build error` (4)
4. `feat(frontend): show use case errors under their field by code` (5)
5. `test(backend): cover the caching behavior and the cached shapes` (6, 7)
6. `docs: record the review's fixes` (3, 8)

Then run `dotnet scripts/BuildTestFormat.cs`, push, and confirm every check on PR #86, CodeQL included.

## Decisions for you

- **Item 4:** option A (Web-scoped `WarningsAsErrors` plus a one-file `.editorconfig` section) or B (`ErrorType` as a union)?
- **Item 5:** codes mapped to fields in the frontend, or a `Field` on `Error`?
- **Item 1:** also turn nullable warnings into errors?
