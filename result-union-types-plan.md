# Plan: replace Ardalis.Result with C# 15 union types

Status: **spike done, go** (2026-12-12, branch `feature/result-union-types` from `develop`, uncommitted; see "Spike results"). Source: Milan Jovanović, [Can C# 15 Union Types Replace the Result Pattern?](https://milanjovanovic.tech/blog/csharp-union-types-vs-result-pattern) (2026-11-21).

## Spike results

I ported `GetUser`, a cached query, and `AddShoppingListItem`, which covers 401, hidden 404, a value object's validation, a handler's own validation and the list's `ETag`. Both run end to end next to the unported code.

**Checks:**

| Check | Result |
|---|---|
| Mediator 3.0.2's source generator and pipeline (`LoggingBehavior`, `CachingBehavior`) with a struct union `TResponse` | Works; no changes needed |
| HybridCache round trip of `Result<UserDto>` | Works with `UseCases/Caching/ResultCacheSerializerFactory` (an `IHybridCacheSerializerFactory` that stores only the value), registered in `AddInfrastructureServices` and `TestCaches`. A new `CachedResultRoundTrip` test (through a shared L2) and `Caching/UserCaching` (real Redis) pass |
| `CachingBehavior` skipping failures | `response is IUnion { Value: Error }` (`System.Runtime.CompilerServices.IUnion`) |
| `TryGetValue` in a handler | Reads well: `if (!Money.Create(…).TryGetValue(out unitPrice, out var error)) return error;`, and it writes straight into an existing nullable local |
| `ToOkResult` and its siblings as a union `switch` | Work. Endpoints whose handler moved to the union compile unchanged, because the union overload is chosen by the receiver's type |
| CS8509 as an error, CS8524 off | No existing switch broke |
| OpenAPI | `scripts/export-openapi.sh` leaves `v1.json` unchanged |
| Tests | Unit 213, functional 239, integration 99 and architecture 22 all pass, and `csharpier check` is clean. The Aspire tests weren't run |

**Running both result types side by side:**

- Inside a project that has `global using Ardalis.Result`, `using Cartly.SharedKernel.Results;` at the top of a file is ambiguous (CS0104). Placed after the file-scoped `namespace` line, it wins, and the build allows it (IDE0065 isn't enforced). Each ported file carries that `using` until step 9, which turns it into a `global using` and removes the in-namespace ones.
- An error class gets a union twin (`UserErrors.NotFoundError`) until its whole feature is ported in one commit. Then the twin takes the original name.
- Code not ported yet (Core's `Money.Create` and `Quantity.Create`) is called through `UseCases/Results/ArdalisResultBridge.ToUnion()`, which is deleted with Ardalis.Result.

**The behavior change, measured:**

- Of the five `ShoppingListItemsPost.NamesTheFieldOfAnInvalidAmountOrQuantity` cases, four never reach the domain, because the request validator answers first with its field.
- The fifth, a unit without a quantity, is the handler's own check. It is now a 400 whose `detail` says "A unit needs a quantity.", and it has its own test, `RefusesAUnitWithoutAQuantity`.

**Noticed:** `AuthenticationErrors.NotSignedIn` gives the 401 a detail ("Sign in to continue."), where `Result.Unauthorized()` had none. Handlers only return it behind authenticated endpoints, so clients don't see it.

**Corrections to this plan from `develop`:**

- On develop, the `<Aggregate>Errors` classes live in UseCases (`UseCases/ShoppingLists/ShoppingListErrors`), and aggregate rules throw exceptions (ADR 032, `Aggregates/<Aggregate>/Exceptions/`). So Core returns results only from `Money`, `Quantity`, `ExchangeRate` and `ListInvitation.Create`.
- ADR numbers 032 and 039 (draft PR #83) are taken, so this change's ADR is **040**.
- Use case folders are verb-only (`ShoppingListItems/Add/`).

## Verdict: worth it, kept simple

Cartly already targets `net11.0` with SDK 11.0.100 (`global.json`), so C# 15 `union` is available without a preview flag. I compiled probes on the pinned SDK to check every piece of the design below (results further down).

The shape follows the article's generic union, `Result<T>(T, Error)`, with one addition: an `Error` is a code, a description and an `ErrorType`. The article's endpoints map each code by hand, but Cartly maps every failure to HTTP in one place (`ResultExtensions`, ADR 009), so the type has to say which status it is.

```csharp
public union Result<T>(T, Error);
public union Result(Success, Error);

// Core: one home per message, named codes.
public static class ShoppingListErrors
{
    public static readonly Error NotFound = Error.NotFound(
        ErrorCodes.ShoppingListNotFound,
        "The shopping list was not found."
    );
}

// UseCases: an Error converts to any Result<T>.
return ShoppingListErrors.NotFound;

// Web: the extension, as today...
return result.ToOkResult(list => list.ToResponse());

// ...or a switch, when an endpoint answers one code differently.
return result switch
{
    ShoppingListDto list => TypedResults.Ok(list.ToResponse()),
    Error { Code: ErrorCodes.ShoppingListNotFound } error => /* this endpoint's own answer */,
    Error error => error.ToProblem(),
};
```

What it buys over Ardalis.Result:

- **Every failure has a stable code** (`ErrorCodes`). Tests, logs and endpoints can match on the code instead of on a status plus a message. The handlers' inline `Result.Forbidden("Only the list's owner can …")` move to `<Aggregate>Errors`, so the rule "one error message, one home" covers every failure.
- **The 412 workaround goes away.** Today a stale `If-Match` is `Result.Error("Concurrency.PreconditionFailed")`, and `ToProblem` finds it by matching a string. It becomes `ErrorType.PreconditionFailed`.
- **The compiler checks the mapping.** `ToProblem` switches on `ErrorType` with no discard arm, and CS8509 is an error. Adding an `ErrorType` fails the build until it is mapped to a status. Today a new `ResultStatus` silently lands in the `_ => 500` arm.
- **Impossible states disappear.** Today a success status can reach `ToProblem`, which throws, and `Created`, `NoContent` and `CriticalError` exist but no code uses them. With the union, a success is the `T` case and an `Error` is always a failure.
- **One fewer dependency, and less code.** The result types become ours, in SharedKernel, and `ResultFields` goes away (below).

The article goes one step further, to per-use-case `Outcome` unions: one error union per handler, a switch inside a switch, and a cast for each failure. Cartly doesn't need that. Endpoints answer through `ResultExtensions`, and the endpoint switch above is there for the rare code that needs its own answer. KISS and YAGNI decide this.

**The cost is up to about 100 C# files (80 in src, 22 in tests; counted with a loose grep, so some won't change) and 16 doc pages.** `v1.json` stays the same. The one behavior change is that domain validation errors lose their field (below).

## What the probes showed (SDK 11.0.100, `net11.0`)

| Question | Result |
|---|---|
| `union` compiles with no flags | Yes |
| `return ShoppingListErrors.NotFound;` (an `Error` field) from a handler returning `Result<Guid>` | Yes |
| `return Success.Instance;` or an `Error` from a handler returning `Result` | Yes |
| The endpoint switch: `Guid id =>`, `Error { Code: ErrorCodes.X } error =>`, `Error error =>` | Yes. The code must be a `const`, so `ErrorCodes` holds `const string`s |
| `ToProblem`'s switch on `ErrorType` with no discard, with `CS8509` set to error and `CS8524` to none in `.editorconfig` | A missing member **fails the build** (`CS8509 … 'ErrorType.PreconditionFailed' is not covered`). `CS8524` (unnamed enum values) is off, so no discard arm is needed |
| `default(Result<T>)` | Holds no case (`Value` is null), so a switch over it throws `SwitchExpressionException`. Only a bug can cause that, so this is acceptable |
| JSON serialization of a success | Writes `T` only (`{"Id":3,"Name":"a"}`) |
| **JSON deserialization of `Result<UserDto>`** | **Throws:** "JSON value type 'Object' is ambiguous for union type … Specify a custom type classifier" (`UserDto` and `Error` are both objects). **This breaks `CachingBehavior`**, which stores whole `Result<T>`s in HybridCache |
| CSharpier 1.4.2 | Formats `union` declarations |
| The union is a struct implementing `IUnion` | Yes, so the success value is boxed. That cost doesn't matter here, since every request does I/O |

## Target design

### SharedKernel: `Cartly.SharedKernel/Results/` (one type per file; Core already depends on SharedKernel)

```csharp
public enum ErrorType
{
    Validation,          // 400
    Unauthorized,        // 401
    Forbidden,           // 403
    NotFound,            // 404
    Conflict,            // 409
    PreconditionFailed,  // 412
    Unavailable,         // 503, generic detail
    Unexpected,          // 500, generic detail (was Error/CriticalError)
}

public sealed record Error
{
    private Error(string code, string description, ErrorType type) { ... }

    public string Code { get; }          // "ShoppingList.NotFound", from ErrorCodes
    public string Description { get; }   // for the user: the problem's detail
    public ErrorType Type { get; }

    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);
    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);
    // …one factory per ErrorType
}

public sealed record Success { public static readonly Success Instance = new(); }

public union Result(Success, Error);
public union Result<T>(T, Error);

// The one helper, for passing a failure on:
// if (!created.TryGetValue(out var price, out var error)) return error;
public static bool TryGetValue<T>(this Result<T> result, out T value, [NotNullWhen(false)] out Error? error);
```

**Factories instead of `new(code, description)`.** A code and a description alone can't tell `ToOkResult` whether an error is a 404 or a 409, so an `Error` needs its type. A public two-argument constructor would need a default type, and forgetting to set it would silently answer 500. So the constructor is private, and the factory's name is the status: `Error.NotFound(code, description)`.

**Left out for now:** a request field on `Error`, several messages per error, and `Map`/`Bind`. Each can be added when something needs it.

### Codes and errors

- **`ErrorCodes`** is one `public static class` of `const string`s in `Cartly.Core/Errors/ErrorCodes.cs`, grouped by area: `ShoppingListNotFound = "ShoppingList.NotFound"`, `ShoppingListTooManyItems`, `UserEmailNotUnique`, `AccountInvalidCode`, `ConcurrencyPreconditionFailed`, and so on.
  - The codes must be constants because a switch arm matches on them.
  - Core is the innermost project that both Web and UseCases see.
  - The account codes live there too: they're plain strings, and one list is easier to find than two.
- **`<Aggregate>Errors`** hold `public static readonly Error` fields, built with the factories:
  - In UseCases, where develop keeps them: `ShoppingListErrors`, `UserErrors`, `InvitationErrors`, `AccountErrors`, `AuthenticationErrors` (`NotSignedIn`, 401) and `ConcurrencyErrors` (`StaleVersion`, 412).
  - In Core: `ValueObjectErrors`, for `Money`, `Quantity` and `ExchangeRate`, and `ListInvitation.Create`'s errors.
  - Aggregate rules stay exceptions (ADR 032).
  - The messages handlers now write inline move here, so each failure has one home with a code: `Result.Forbidden("Only the list's owner can rename it.")` becomes `ShoppingListErrors.OnlyOwnerCanRename`.
  - The rare error that needs a value in its message is a static method: `ShoppingListErrors.TooManyMembers(int limit)`.

### How each kind of code changes

| Today | After |
|---|---|
| `public static readonly Result TooManyItems = Result.Conflict("…");` | `public static readonly Error TooManyItems = Error.Conflict(ErrorCodes.ShoppingListTooManyItems, "…");` |
| `return Result.Forbidden("Only the list's owner can …");` (inline) | `return ShoppingListErrors.OnlyOwnerCanRename;` |
| `return Result.Success();` / `return dto;` | `return Success.Instance;` / `return dto;` |
| `Result<Money>.Invalid(new ValidationError { ErrorMessage = "…" })` | `return ValueObjectErrors.NegativeAmount;` |
| `Result<ListInvitation>.Invalid(new ValidationError("expiresInDays", "…"))` | `return ListInvitationErrors.LifetimeOutOfRange;` |
| `AccountErrors.PasswordRejectedResult(descriptions)` (one error per rule) | `AccountErrors.PasswordRejected(descriptions)`: one `Validation` error whose description is Identity's descriptions joined with a space |
| `Money.Create(…).ForField("unitPrice")` (`ResultFields`) | `Money.Create(…)`. `ResultFields` and its test are deleted |
| `if (!created.IsSuccess) return created.Map();` then `created.Value` | `if (!created.TryGetValue(out var price, out var error)) return error;` |
| `ConcurrencyResults.StaleVersion()` (`Error` with a code) | `return ConcurrencyErrors.StaleVersion;` (`PreconditionFailed`) |
| `ResultExtensions.ToProblem(IResult)` switching on `ResultStatus` | `ToProblem(this Error)` switching on `error.Type` with no discard arm: `Problem(status, detail)`, with a generic detail for `Unavailable` and `Unexpected`. `ToOkResult` and its siblings become `result switch { T value => Ok(map(value)), Error error => error.ToProblem() }` |
| `response is IResult { Status: not Ok }` in `CachingBehavior` | `response is IUnion { Value: Error }` |
| Tests: `result.Status.ShouldBe(ResultStatus.NotFound)` | `result.ShouldFailWith(ErrorCodes.ShoppingListNotFound)` (a small test helper), which is stricter than a status alone |

### Endpoints

- **Default: the extensions.** `result.ToOkResult(map)`, `ToCreatedResult`, `ToNoContentResult` and `ToAcceptedResult` keep their names and signatures, so most endpoint files only change their `using`.
- **When an endpoint needs it: a switch.** It has one arm per success type, an arm per code the endpoint answers differently, and always a last `Error error => error.ToProblem()`. That keeps every problem body built in one place (ADR 009).
- **Rule change:** in `.claude/rules/results-and-exceptions.md`, replace "Endpoints never `switch` on `ResultStatus`" with: "An endpoint switches only to answer a specific code differently, and ends with `Error error => error.ToProblem()`. It never builds a problem by hand or maps an `ErrorType` itself." No endpoint needs a code-specific answer today, so none uses the switch yet.

### Compiler settings

In `backend/.editorconfig` (where the repository already sets diagnostic severities), each with a comment:

```ini
dotnet_diagnostic.CS8509.severity = error  # a switch expression must cover every ErrorType
dotnet_diagnostic.CS8524.severity = none   # ...but not unnamed enum values, which only a cast can make
```

### The behavior change: domain validation errors lose their field

Request validators still answer 400 with `errors` by field, so most bad input is unchanged. What changes are the `Validation` errors that come from the domain and Identity. They become a plain 400 problem with the message as its `detail`, and no `errors` map.

Today these 400s name a field, through `ResultFields.ForField` or a `ValidationError` identifier:

| Handler | Field today | Reachable past the request validator? |
|---|---|---|
| `ChangePassword` | `currentPassword` (wrong password), `newPassword` (Identity rejects it) | Yes: a wrong current password |
| `ResetPassword`, `ConfirmEmail` | `code` (wrong or expired) | Yes: an expired link |
| `RegisterUser` | `password` (Identity rejects it) | Rarely: the validator checks the length, Cartly's only rule |
| `AddShoppingListItem`, `UpdateShoppingListItem` | `quantity`, `unitPrice` | Rarely: the validators check decimals and whole numbers too |
| `CreateInvitation` (`ListInvitation.Create`) | `expiresInDays`, `maxUses` | Rarely: the validator checks the ranges |

In the frontend, `fieldErrorsFrom` finds no `errors` and returns none, and the page shows the problem's `detail` with `problemMessage`. So a wrong current password shows as the form's message, not under its field.

The functional tests that assert these fields (`AuthChangePasswordPost`, `AuthResetPasswordPost`, `AuthConfirmEmailPost`, `AuthRegisterPost`, `ShoppingListItemsPost`, `ShoppingListItemPatch`, and the invitation tests) change to assert the status and the `detail`.

If the field matters later, a `Field` on `Error` brings it back without changing anything else.

## Steps

Each step is one commit that builds and passes `dotnet scripts/BuildTestFormat.cs --backend`, all on one `feature/result-union-types` branch from `develop`.

1. **Spike — done, go** (see "Spike results"; its code is the start of steps 3 and 4). Add the `Results/` types and `ErrorCodes`, then port one vertical slice and one cached query:
   - The slice is `AddShoppingListItem`: a value object `Validation`, an aggregate `Conflict`, `NotFound` and `Forbidden`, with its endpoint on `ToOkResult`.
   - The cached query is `GetUser`.

   Then confirm three things:
   - The Mediator source generator accepts a struct union as `TResponse` and runs the pipeline behaviors.
   - **HybridCache can round-trip `Result<T>`.** The preferred fix is a custom `IHybridCacheSerializer<Result<T>>` factory (registered in `AddInfrastructureServices`) that writes only the `T` case. That is safe because `CachingBehavior` stores only successes. The fallback is System.Text.Json's union type classifier, as the exception text suggests. `CachedResultRoundTrip` must pass.
   - `TryGetValue` reads well in a real handler.

   Stop here if any of these fails, and record why in the ADR.
2. **Write ADR 040, "Results as union types".** It supersedes the Ardalis.Result parts of ADR 009. ADR 009's problem details contract stays, except that domain validation errors no longer carry a field. The ADR records the design above, why `Error` carries an `ErrorType`, what was left out for now, the rejected per-use-case `Outcome` unions, the endpoint switch rule, and the HybridCache decision.
3. **SharedKernel types and `ErrorCodes`,** with unit tests: `ErrorToProblem`, with one case per `ErrorType`. Set the `.editorconfig` severities.
4. **Web, both result types side by side.** Add the new `ResultExtensions` overloads next to the old ones, port `CachingBehavior`, and add the HybridCache serializer. `ResultExtensionsToProblem` covers every `ErrorType`.
5. **Core:**
   - Add `ValueObjectErrors`, then port `Money`, `Quantity`, `ExchangeRate` and `ListInvitation.Create`.
   - Port their callers in the same commit, which removes the uses of `ArdalisResultBridge.ToUnion()` that the spike added.
6. **UseCases, one feature per commit:** `Users`, `ShoppingLists`, `ShoppingListItems`, `ShoppingListMembers`, `Invitations`, `Authentication` (the `AccountErrors` codes move to `ErrorCodes`), `ConcurrencyResults` → `ConcurrencyErrors`, and `IIdentityService`. Each commit renames its error class's twins (`NotFoundError` → `NotFound`).
   - Inline messages move to their `<Aggregate>Errors` as you go.
   - Remove the `.ForField(...)` calls, then delete `ResultFields` and `ResultFieldsForField`.
7. **Infrastructure:** `IdentityService` and `IdentityResultExtensions.ToApplicationResult`. Identity's codes become `AccountErrors`, `UserErrors.EmailNotUnique` or an `Unexpected` error. Also port the repository and query services that return results.
8. **Tests:**
   - About 53 `ShouldBe(ResultStatus.X)` assertions become `ShouldFailWith(ErrorCodes.X)`.
   - The functional tests in the behavior-change table assert the `detail` instead of `errors.<field>`.
   - Every other functional test should pass unchanged.
9. **Remove Ardalis.Result:**
   - Delete the old `ResultExtensions` and `ArdalisResultBridge`, and rename `UnionResultExtensions` to `ResultExtensions`.
   - Replace the `global using Ardalis.Result` lines with `global using Cartly.SharedKernel.Results`, and remove the in-namespace `using`s.
   - Drop the `// Spike` comments, including the one on the `.editorconfig` severities.
   - Drop the package from `Directory.Packages.props` and the csproj files.
   - Run `dotnet restore` and commit the `packages.lock.json` files.
   - Update `ArchitectureTests/Layers.cs` so no project may reference `Ardalis.Result`.
10. **Docs:**
    - `.claude/rules/results-and-exceptions.md`: the table, every snippet, the endpoint switch rule, and the `ForField` checklist item, which is removed.
    - `AGENTS.md` §4.
    - `CLAUDE.md`: its Architecture section mentions `Ardalis.Result` and `ResultFields.ForField` several times.
    - Doc pages: `docs/content/stack/domain-toolkit.md`, `mediator.md`, `fastendpoints.md`, `hybridcache-and-redis.md`, `testing.md`, `guides/adding-a-feature.md`, `guides/project-map.md`, `guides/frontend.md` (the 400 without `errors`), `patterns.md`, and ADRs 009, 017 and 019, each with a link to 032.
    - Run `scripts/check-doc-snippets.py`.
    - Update the `TODO.md` item "Review `ResultFields`" as settled, since the class is gone.
11. **Verify:** run `dotnet scripts/BuildTestFormat.cs` (full, Docker tests included), then `scripts/export-openapi.sh`, and confirm `v1.json` is **unchanged**.

## Later, not in this change

- **A `Field` on `Error`**, if a form needs a domain error under its control again (the wrong current password is the likely first one).
- **Send the code to the client** as a problem details extension (`"code": "ShoppingList.NotFound"`). The frontend could then branch on a code instead of a status. This adds a field to every 4xx response (ADR 009, `v1.json`, `problem.ts`), so it's a decision of its own, made once the codes exist.

## Risks

| Risk | Mitigation |
|---|---|
| HybridCache can't deserialize `Result<T>` | The spike (step 1). The plan is a custom serializer; `CachedResultRoundTrip` and `Caching/UserCaching` guard it |
| Mediator's generator or FastEndpoints mishandles struct unions | The spike (step 1), before any wide change |
| Unions are a month-old language feature, so analyzer or IDE support may lag | The build already fails on analyzer warnings, so the spike shows any problem. CSharpier 1.4.2 is fine |
| Domain validation errors show as a form message, not under their field | The request validators catch most of them first. The behavior-change table lists the rest, and a `Field` can come back later |
| Turning off `CS8524` hides an `ErrorType` made by a cast | Only a bug makes one. The switch then throws `SwitchExpressionException` (500), as today's `_ => 500` would answer |
| Endpoint switches spread the status mapping around | The rule: every switch ends with `error.ToProblem()`, and only a specific code gets its own arm |
| Losing Ardalis's `Map`/`Bind` makes handlers wordier | `TryGetValue` keeps passing a failure on to one line, and handlers here rarely chain more than one result |
| Large diff for little runtime change | Steps are small, mechanical commits. The unchanged OpenAPI document and functional tests show the contract held |
