---
paths:
  - "backend/**"
---

# Backend conventions: where code goes, naming, dependencies

Extends [AGENTS.md](../../AGENTS.md) §2, §7 and §11; when they disagree, AGENTS.md wins. The reasons are in the [ADRs](../../docs/content/architecture-decisions/) and [Principles](../../docs/content/architecture/principles.md). The other rules in this folder hold the recipes: [endpoints](endpoints.md), [use cases](use-cases.md), [results and exceptions](results-and-exceptions.md), [domain model](domain-model.md), [persistence](persistence.md), [testing](testing.md).

## When this applies
Any change under `backend/`. Read it before creating a class, to decide where it goes and what it's called.

## Where a piece of code goes
Walk this list from the top and stop at the first match:

1. **A rule about one aggregate's own state** → a method on the aggregate root (`ShoppingList.AddItem`), or on a child entity that the root calls (`internal` on `ShoppingListItem`).
2. **A rule about one value's own data** → the value object (`Money.Add`, `Quantity.Create`, `ShoppingListName.Validate`).
3. **A domain rule or calculation that spans several domain objects and belongs to none of them** → a domain service in Core ([domain model](domain-model.md#domain-services), ADR 029). Rare: Cartly has none yet.
4. **Orchestration of one request:** who is calling, loading, authorization, saving, cache invalidation, emails → a use case handler in `UseCases/<Feature>/<Verb>/` ([use cases](use-cases.md)).
5. **Talking to the outside world** (Postgres beyond `IRepository<T>`, SMTP, Identity, Redis) → an Infrastructure class behind a port: `Core/Interfaces` for external resources (`IEmailSender`), `UseCases/Interfaces` for ports that return use-case DTOs or the caller (`IIdentityService`, `ICurrentUser`, list query services).
6. **HTTP:** a route, a request DTO, validation, the status code → an endpoint in `Web/Endpoints/<Feature>/<Verb>/` ([endpoints](endpoints.md)).
7. **Cross-cutting request behavior** (logging, caching) → a Mediator pipeline behavior in `Web/Behaviors/`, or middleware in `Web/Middleware/`.

Never move a class to another layer to dodge writing the right abstraction (AGENTS.md §2). `Cartly.ArchitectureTests` fails the build of a wrong reference.

## Naming

| Thing | Convention | Example |
|---|---|---|
| Types, methods, properties | PascalCase | `ShoppingList`, `AddItem`, `OwnerId` |
| Constants (`const`, `static readonly`) | PascalCase, never `UPPER_CASE` or underscores (CA1707 is an error) | `MaxItems`, `MaxLength`, `AuthenticationPolicy` |
| Interfaces | `I` + noun | `IEmailSender`, `IListUsersQueryService` |
| Private fields | `_camelCase` | `_items`, `_db`, `_logger` |
| Parameters and locals, primary-constructor ones too | camelCase, no underscore (IDE1006 is an error) | `shoppingLists`, `currentUser` |
| Async methods | `Async` suffix, last parameter `CancellationToken cancellationToken` | `ListAsync(int page, int perPage, CancellationToken cancellationToken)` |
| Vogen ids and primitives | the noun, no `Vo`/`Value` suffix | `ShoppingListId`, `ShoppingListName`, `StoreName` |
| Commands, queries, handlers | `<VerbNoun>Command`/`Query`, `<VerbNoun>Handler` | `AddShoppingListItemCommand`, `AddShoppingListItemHandler` |
| Endpoints | `<VerbNoun>Endpoint`, in the folder `<Verb>` of its feature | `AddShoppingListItemEndpoint` in `ShoppingListItems/Add/` |
| DTOs | `<Name>Dto` in UseCases, `<Name>Record` for Web responses | `ShoppingListDto`, `ShoppingListRecord` |
| Domain exceptions | `<Rule>Exception`, in `Aggregates/<Aggregate>/Exceptions/` | `TooManyItemsException` |
| Errors (handler results) | `<Aggregate>Errors`, in `UseCases/<Aggregate>/` | `ShoppingListErrors.NotFound` |
| Specifications | `<Entity>By<What>Specification` | `ShoppingListByIdSpecification`, `UsersByIdsSpecification` |
| Domain events | a past-tense fact + `Event` | `ListInvitationCreatedEvent`, `UserRegisteredDomainEvent` |
| EF configurations | `<Entity>Configuration` | `ShoppingListItemConfiguration` |
| Options classes | `<Area>Settings` (newer) or `<Area>Configuration` (older, `MailserverConfiguration`) | `CachingSettings`, `JwtSettings` |
| Tables | snake_case plural, explicit `ToTable` | `shopping_lists`, `shopping_list_items` |
| Test classes | `<Type><Member>` | `ShoppingListAddItem`, `GetUserHandlerHandle` |

One type per file, named after the type (AGENTS.md §3). Namespaces follow the folders (`Cartly.UseCases.ShoppingListItems.Add`); `VogenEfCoreConverters` is the one exception (folder `Data/Converters/`, namespace `...Data.Configurations`), kept because every configuration names it.

## Dependency injection

- **Primary constructors,** with camelCase parameters.
- **Services keep each dependency in a `private readonly` field** and use the field: query services, `IdentityService`, email senders, behaviors, middleware, event handlers, domain services. `ConventionTests.Services_KeepConstructorDependenciesInReadonlyFields` checks it.
- **Handlers and endpoints use the parameter directly,** since they're thin and use it in one method.

`backend/src/Cartly.Infrastructure/Data/Queries/ListUsersQueryService.cs`:
```csharp
public class ListUsersQueryService(ApplicationDatabaseContext db) : IListUsersQueryService
{
    private readonly ApplicationDatabaseContext _db = db;
```

- **An interface only at a boundary** (database beyond the repository, email, clock, identity, the caller) **or for a real second implementation.** A class with one implementation and no boundary is injected as itself, or not injected at all. Check [When To Abstract](../../docs/content/architecture/design-decisions.md#when-to-abstract) first.
- **Register** Infrastructure's services in `InfrastructureServiceExtensions.AddInfrastructureServices`, and Web's in `Web/Configurations/`. Mediator handlers and FastEndpoints endpoints and validators are discovered; don't register them.
- **Lifetimes:** scoped for anything that touches the `DbContext` or the request; singleton only for stateless, thread-safe services. Never inject a scoped service into a singleton.
- **Time is `TimeProvider`,** injected, never `DateTime.Now`/`DateTimeOffset.UtcNow`: tests freeze it (`factory.Time`). The domain takes `DateTimeOffset now` as an argument.

## Options

`AddOptions<T>().Bind(section)`, explicit rules (`.Validate(...)` with a message, or an `IValidateOptions<T>`), then `.ValidateOnStart()`. Defaults live in the options class, never in `appsettings*.json`. Never `GetSection(...).Get<T>() ?? new T()`. A new options type joins `OptionsRegistration` (functional tests).

`backend/src/Cartly.Web/Configurations/OptionConfigurations.cs`:
```csharp
services
    .AddOptions<WebAppSettings>()
    .Bind(configuration.GetSection(WebAppSettings.SectionName))
// ...
    .ValidateOnStart();
```

## Style

- **Explicit null checks:** `is null` / `is not null`, never `x is { } y` (`CodeStyleTests`).
- **Strings:** an explicit `StringComparison`; `CultureInfo.InvariantCulture` for anything stored or parsed back.
- **Logging:** `ILogger<T>` (T is the class that logs), message templates with PascalCase placeholders (`"{UserId} created"`), never interpolation. Log ids, never DTOs, commands, emails, tokens or links. Hot paths use `LogMessages` (ADR 028).
- **Comments say why,** not what.
- **Analyzer warnings are errors.** Fix the code; suppress only in `.editorconfig` with a reason, or with `[SuppressMessage(..., Justification = "...")]`, never a bare `#pragma`.

## Checklist
- [ ] The code sits at the first matching level of "Where a piece of code goes".
- [ ] Names follow the table; constants are PascalCase.
- [ ] Every kept dependency of a service is a `private readonly` field.
- [ ] No new interface without a boundary or a second implementation.
- [ ] From `backend/`: `dotnet csharpier format .`, `dotnet build Cartly.slnx` (analyzers), `dotnet test tests/Cartly.ArchitectureTests`.
