---
title: "Testing"
weight: 70
---

# Testing

## Overview
Cartly's backend has five test projects. Each tests a different slice, with the tools that suit it:

| Project | What it tests | Main tools |
|---|---|---|
| `Cartly.UnitTests` | Core and UseCases in isolation, with no I/O | xUnit v3, Shouldly, NSubstitute, `FakeLogger` |
| `Cartly.IntegrationTests` | Infrastructure against a real Postgres: repositories, `IdentityService`, query services, migrations | Testcontainers |
| `Cartly.FunctionalTests` | The whole HTTP pipeline, from request to Postgres and back | `WebApplicationFactory`, Testcontainers (Postgres and Redis), `FakeTimeProvider`, Ardalis.HttpClientTestExtensions |
| `Cartly.ArchitectureTests` | The layering and conventions | NetArchTest |
| `Cartly.AspireTests` | The whole local composition, and browser journeys | Aspire.Hosting.Testing, Playwright |

- [xUnit v3](https://xunit.net/) runs the tests.
- [Shouldly](https://docs.shouldly.org/) writes the assertions; `backend/tests/Shared/ResultAssertions.cs` adds `ShouldSucceed()` and `ShouldFailWith(...)` for results (`result.ShouldFailWith(UserErrors.NotFound)`).
- [NSubstitute](https://nsubstitute.github.io/) makes the test doubles.

The frontend's specs use Vitest; see [The frontend guide]({{< relref "guides/frontend" >}}).

## Why Cartly uses it
The layering of [ADR 006]({{< relref "architecture-decisions/adr-006-testing-strategy" >}}) follows ardalis/CleanArchitecture: many fast unit tests for the rules, and real-database tests for everything that touches Postgres.

Cartly never uses EF Core's in-memory provider. It doesn't enforce unique indexes, cascades or raw SQL the way Postgres does, so tests against it can pass while production fails.

## Configuration
- **The runner:** `global.json` (repository root) sets `"test": { "runner": "Microsoft.Testing.Platform" }`, so `dotnet test` runs on Microsoft.Testing.Platform, not VSTest ([ADR 035]({{< relref "architecture-decisions/adr-035-microsoft-testing-platform" >}})). Its options differ: `--output Detailed` lists every test, `--filter` still takes the VSTest syntax, `--max-parallel-test-modules 1` runs the projects one at a time (CI does, so no container starts while the browser test signs in), and a project that runs no tests exits with code 8, so a filter that empties one needs `--ignore-exit-code 8`.
- **Shared code:** `backend/tests/Shared/`, linked into the projects that need it:
  - `PostgresTestDatabase` (integration and functional) starts one Postgres container per test run, with a fresh database per test host;
  - `RedisTestCache` (functional only) starts one Redis container, and each host gets its own key prefix;
  - `TestCategories` (integration, functional and Aspire) defines the `RequiresDocker` trait.
- **Other containers:** `SmtpEmailSenderSend` (integration) starts a Mailpit container of its own, to test delivery, the HTML and text parts, and that a password never goes out without TLS. `EmailQueueDelivery` adds a RabbitMQ container, to test the email queue end to end.
- **Sequential functional tests:** `backend/tests/Cartly.FunctionalTests/xunit.runner.json` turns off parallel test collections, because FastEndpoints keeps static state.
- **The functional test host:** `CustomWebApplicationFactory<Program>` runs the API in the `Testing` environment (not Development: no seed data, no development-only pages), migrates its own fresh database, replaces the email sender (`FakeEmailSender`, as `factory.EmailSender`, which still renders the templates) and the clock (`FakeTimeProvider`, as `factory.Time`), and passes a random JWT signing key (`factory.JwtSigningKey`).
- **Packages:** in `backend/Directory.Packages.props`, with a `packages.lock.json` per test project, except `Cartly.AspireTests`.

## Usage in Cartly
**Unit tests** substitute the repository and call the handler directly.

`backend/tests/Cartly.UnitTests/UseCases/Users/GetUserHandlerHandle.cs`:
```csharp
private readonly IRepository<User> _repository = Substitute.For<IRepository<User>>();

private Task<Result<UserDto>> Get() =>
    new GetUserHandler(_repository)
        .Handle(new GetUserQuery(UserId.From(1)), TestContext.Current.CancellationToken)
        .AsTask();
```

**Integration tests** derive from `BaseEfRepoTestFixture`, which gives each test class a fresh database built by the real migrations, with the Infrastructure services registered as the app registers them. `MigrationDrift`, one of them, fails when the model has changes no migration captures, or when the migrated schema differs from the model.

**Functional tests** sign in for real. `TestSession` is a browser's side of a session: a cookie jar on `https://localhost` that drives login, fetches an antiforgery token and sends it on unsafe requests, as the Angular app does. `factory.CreateSignedInSessionAsync()` creates a confirmed account and signs it in.

`backend/tests/Cartly.FunctionalTests/ShoppingLists/ShoppingListsGet.cs`:
```csharp
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListsGet(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ListsOnlyTheCallersListsWithTheirTotals()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
```

**Architecture tests** turn ADR 001's layering into assertions with NetArchTest. They check:
- the references between projects;
- forbidden namespaces per layer;
- where handlers and domain event handlers live;
- the `Command`/`Query` suffixes;
- how services keep their dependencies.

`backend/tests/Cartly.ArchitectureTests/LayerDependencyTests.cs`:
```csharp
public void UseCases_DependOnNeitherInfrastructureNorWeb() =>
    AssertNoDependencies(
        Layers.UseCases,
        Layers.InfrastructureNamespace,
        Layers.WebNamespace,
        "Microsoft.EntityFrameworkCore",
```

**Aspire tests** start the real AppHost once per run (`AppHostFixture`), with throwaway containers, and wait for the API and the Angular app to be healthy:
- `AppHostStartup` is the smoke test: it calls `/alive` and `/health`.
- `EndToEnd/` holds the Playwright browser tests of critical journeys, which save a trace and a screenshot when they fail. There's one so far, `SignIn` (the seeded admin signs in and sees the users); Chromium is installed on first use.

## Project conventions
- **One class per member or behavior,** named `<Type><Member>`: `GetUserHandlerHandle`, `UserCreate`, `ShoppingListsGet`. Method names read as sentences (`ListsOnlyTheCallersListsWithTheirTotals`).
- **Pass `TestContext.Current.CancellationToken`** wherever a test calls something cancellable.
- **Mark every class that needs a container** `[Trait(TestCategories.Name, TestCategories.RequiresDocker)]`. A machine without Docker skips them with `--filter "Category!=RequiresDocker"` (`BuildTestFormat.cs --no-docker`).
- **Each test uses its own data:** new users and lists per test, since the classes in a project share one database.
- **Cover each result a handler can return** in unit tests: success, `NotFound`, `Forbidden`, and the permission that overrides ownership. Cover the HTTP contract (status codes, problem details, headers) in functional tests.
- **Keep browser tests to journeys.** Rules belong in the unit and functional tests, which are faster and fail more precisely.
- **A deliberately public endpoint** goes into `EndpointAuthorization`'s list of anonymous routes.

## Gotchas and limitations
- **Docker or Podman is required** for the integration, functional and Aspire tests. With Podman:
  - the integration and functional tests need `DOCKER_HOST` pointed at Podman's socket and `TESTCONTAINERS_RYUK_DISABLED=true`;
  - the Aspire tests need `ASPIRE_CONTAINER_RUNTIME=podman`.

  `PostgresTestDatabase` removes its container when the run ends, since Ryuk can't under Podman.
- **Moving the clock affects the whole host.** The cookie, the stamp validator and HybridCache all read `factory.Time`, so a test that advances it gets its own factory, as `SessionStampValidation` does.
- **Cache-hit tests advance the clock first.** HybridCache treats an entry stored at the instant its tag was removed as removed, so a test that expects a hit right after a removal advances `factory.Time`.
- **Test helpers that write outside a use case** (`factory.CreateUserAsync`) also drop the cache tags the use case would have dropped.
- **The Aspire tests are slow,** about a minute and a half, because the AppHost runs `npm ci` and the Angular dev server. They also need a trusted development certificate.
- **No test for the frontend and backend together** beyond the browser journeys. The generated `api-types.ts`, checked for staleness in CI, keeps the two in step.

## Further reading
- [xUnit v3](https://xunit.net/docs/getting-started/v3/whats-new), [Shouldly](https://docs.shouldly.org/), [NSubstitute](https://nsubstitute.github.io/help/getting-started/), [Testcontainers for .NET](https://dotnet.testcontainers.org/), [NetArchTest](https://github.com/BenMorris/NetArchTest), [Playwright for .NET](https://playwright.dev/dotnet/).
- [Integration tests in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests) (`WebApplicationFactory`), and [Aspire testing](https://learn.microsoft.com/en-us/dotnet/aspire/testing/overview).
- [Adding a feature, step 9]({{< relref "guides/adding-a-feature#9-tests" >}}): tests for a new feature at every level.
- `backend/tests/Cartly.AspireTests/README.md`: running the browser tests and reading their traces.
