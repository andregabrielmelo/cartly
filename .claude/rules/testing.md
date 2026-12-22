---
paths:
  - "backend/tests/**"
---

# Backend tests

Extends [AGENTS.md](../../AGENTS.md) §9; when they disagree, AGENTS.md wins. Decision: ADR 006. Background: [Testing](../../docs/content/stack/testing.md).

## When this applies
Every backend change: a change in observable behavior changes or adds tests in the same commit.

## Which project
| What changed | Test it in | Folder and class |
|---|---|---|
| An aggregate or value object method | `Cartly.UnitTests` | `Core/<Name>Aggregate/<Root><Method>` (`ShoppingListAddItem`), `Core/ValueObjects/<Type><Member>` |
| A handler's decisions | `Cartly.UnitTests` | `UseCases/<Aggregate>/<VerbNoun>HandlerHandle` (`GetUserHandlerHandle`) |
| A configuration, migration, query service, repository or Identity adapter | `Cartly.IntegrationTests` (real Postgres) | on `BaseEfRepoTestFixture` |
| An HTTP contract: route, status, problem body, headers, validation, authorization | `Cartly.FunctionalTests` | `<Feature>/<Resource><Verb>` (`ShoppingLists/ShoppingListItemsPost`), cross-cutting in `Security/`, `Caching/`, `Middleware/` |
| Layering, placement or naming | `Cartly.ArchitectureTests` | fix the code, not the rule (AGENTS.md §9) |
| A critical user journey | `Cartly.AspireTests/EndToEnd` (Playwright) | journeys only, never rules |

## Steps
1. **Pick the project** from the table; a domain rule gets a unit test even when a functional test covers the route.
2. **Name** the class `<Type><Member>` and each method as a sentence about the behavior (`IsIdempotentOnTheItemsId`, `RefusesMoreThanTheMaximum`). One behavior per test, Arrange-Act-Assert separated by blank lines.

   `backend/tests/Cartly.UnitTests/Core/ShoppingListAggregate/ShoppingListAddItem.cs`:
   ```csharp
   [Fact]
   public void IsIdempotentOnTheItemsId()
   {
       var list = New();
       var id = ShoppingListItemId.New();
       Add(list, "Milk", id: id);

       Add(list, "Milk again", id: id);

       list.Items.ShouldHaveSingleItem().Name.Value.ShouldBe("Milk");
   }
   ```
3. **Unit tests of handlers** substitute the repository and ports with NSubstitute and call `Handle` directly; no EF Core, no in-memory provider.
4. **Functional tests** sign in for real and use their own data:

   `backend/tests/Cartly.FunctionalTests/ShoppingLists/ShoppingListItemsPost.cs`:
   ```csharp
   [Trait(TestCategories.Name, TestCategories.RequiresDocker)]
   public class ShoppingListItemsPost(CustomWebApplicationFactory<Program> factory)
       : IClassFixture<CustomWebApplicationFactory<Program>>
   {
       [Fact]
       public async Task AddsAPricedItemWithItsLineTotal()
       {
           var (_, session) = await factory.CreateSignedInSessionAsync();
           var list = await CreateAsync(session);
   ```
   - `factory.CreateSignedInSessionAsync(role)` returns the user and a `TestSession` (a cookie jar that sends the antiforgery token); `factory.CreateUserAsync(role)` only creates the account.
   - Shared calls for a feature go in a static helper (`ShoppingListApi`), imported with `using static`.
   - Status codes with `Ardalis.HttpClientTestExtensions` or by asserting the response; emails through `factory.EmailSender`.
5. **Run** the project you touched, then the whole solution before calling it done.

## What to cover
- **Aggregate methods:** success, each refusal (`Should.Throw<TooManyItemsException>(...)`), limits at the boundary, idempotent repeats.
- **Value objects:** valid, each invalid input, normalization (trimming), equality, rounding by currency.
- **Handlers:** every result they can return, through `backend/tests/Shared/ResultAssertions.cs` (`ShouldSucceed()` returns the value, `ShouldFailWith(error or type)` the `Error`): success, `NotSignedIn`, hidden `NotFound` for a caller not on the resource, the named `Forbidden` for a non-owner, the permission that overrides ownership, the `Invalid` error for a value `TryCreate` refuses, stale version.
- **Endpoints:** the success status and body, a 400 with the field name, each failure status, 401 signed out, and for a public route its entry in `EndpointAuthorization`.
- **Persistence:** constraints, cascades, the concurrency token, a query service's paging, filtering and ordering.

## Rules
- **`TestContext.Current.CancellationToken`** wherever something takes a token.
- **`[Trait(TestCategories.Name, TestCategories.RequiresDocker)]`** on every class that needs Postgres or Redis (integration, functional); a machine without Docker skips them with `--filter "Category!=RequiresDocker"`.
- **Each test makes its own users and lists;** classes in a project share one database, and functional classes run one at a time (FastEndpoints' static state).
- **Shouldly** for assertions, **NSubstitute** for doubles; no other assertion or mocking library.
- **The clock:** a test that moves `factory.Time` gets its own factory (as `SessionStampValidation` does). A test expecting a cache hit right after a removal advances the clock first.
- **Writes outside a use case** (helpers creating users) drop the cache tags the use case would.
- **Never use EF Core's in-memory provider,** and no test authentication handler.
- **A solution-wide run passes `--max-parallel-test-modules 1`:** a container another project starts would make Chromium abandon the browser test's request (`net::ERR_NETWORK_CHANGED`).
- Underscores are allowed in test method names (CA1707 is off in `tests/`), but sentence names without them are the norm.

## Checklist
- [ ] Every new `Result` path and every new status code has a test.
- [ ] Classes named `<Type><Member>`, methods as sentences, AAA.
- [ ] `RequiresDocker` on container-backed classes.
- [ ] From `backend/`: `dotnet test Cartly.slnx --max-parallel-test-modules 1` (Podman: `DOCKER_HOST` and `TESTCONTAINERS_RYUK_DISABLED=true`), and report the actual results.
