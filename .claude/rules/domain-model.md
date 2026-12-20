---
paths:
  - "backend/src/Cartly.Core/**"
---

# Domain model: aggregates, value objects, relations, domain services

Extends [AGENTS.md](../../AGENTS.md) §5 and the design principles; when they disagree, AGENTS.md wins. Decisions: ADR 005 (Vogen ids), ADR 019 (primitives, enums and SmartEnums), ADR 020 and 024 (concurrency), ADR 021 (sharing), ADR 029 (domain services). The persistence side of each step is in [persistence](persistence.md).

## When this applies
Adding or changing an aggregate, a child entity, a value object, an enum, an error, a specification, a domain event or a domain service. Model on `Aggregates/ShoppingListAggregate/` (a root with children) and `Aggregates/UserAggregate/` (a small root with events).

## Steps: a new aggregate
1. **Folder** `backend/src/Cartly.Core/Aggregates/<Name>Aggregate/`, holding the root, its children, its id and primitives, and the sub-folders it needs: `Errors/`, `Events/`, `Handlers/`, `Specifications/`. No empty folders.
2. **The id:** a Vogen value object, `<Name>Id`.
   - **Made by the app (the default for new aggregates):** `[ValueObject<Guid>]` with `New() => From(Guid.CreateVersion7())`. A client can then make a child's id, and a retried add is idempotent.
   - **Made by the database:** `[ValueObject<int>(deserializationStrictness: DeserializationStrictness.AllowAnything)]` with a `Validate` for `> 0` (only `UserId`, because Identity's account points at it).

   `backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/ShoppingListId.cs`:
   ```csharp
   [ValueObject<Guid>]
   public readonly partial struct ShoppingListId
   {
       public static ShoppingListId New() => From(Guid.CreateVersion7());
   ```
3. **The root:** `EntityBase<TSelf, TId>` and `IAggregateRoot` (from the `Redakas.SharedKernel` package, ADR 041), plus Core's own `IHasTimestamps` (`CreatedAtUtc`/`UpdatedAtUtc` with private setters, set only by the interceptor) and `IHasOptimisticLock` (`Core/Interfaces`; `int Version { get; private set; } = 1`) when it's edited concurrently. Limits are `public const int Max...`.

   `backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/ShoppingList.cs`:
   ```csharp
   public class ShoppingList
       : EntityBase<ShoppingList, ShoppingListId>,
           IHasTimestamps,
           IAggregateRoot,
           IHasOptimisticLock
   {
       public const int MaxItems = 500;

       public const int MaxMembers = 50;

       // For EF Core.
       private ShoppingList() { }
   ```
4. **Construction:** a private parameterless constructor for EF, and a `public static <Name> Create(...)` that takes valid value objects, makes the id, and guards what only a bug could get wrong (`Guard.Against.Null(currency)`).
5. **State:** properties with `private set`. Children in a `private readonly List<T>`, exposed read-only:

   `backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/ShoppingList.cs`:
   ```csharp
   private readonly List<ShoppingListItem> _items = [];
   // ...
   public IReadOnlyCollection<ShoppingListItem> Items => _items.AsReadOnly();
   ```
6. **Behavior:** one public method per thing the business does (`AddItem`, `RemoveMember`, `Rename`). Actions return `void`; one that can be refused throws its rule's exception (ADR 032). Never return `this` (CQS). Time comes in as `DateTimeOffset now`, the acting user as a `UserId`. Make repeats harmless where a client may retry (adding an existing id succeeds and changes nothing).

   `backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/ShoppingList.cs`:
   ```csharp
   if (FindItem(id) is not null)
   {
       return;
   }
   if (_items.Count >= MaxItems)
   {
       throw new TooManyItemsException();
   }
   ```
7. **Exceptions:** `Exceptions/<Rule>Exception.cs`, one sealed class per rule deriving from `DomainException` (Redakas.SharedKernel's, ADR 044), with a `public const string DefaultMessage` written for the user ([results and exceptions](results-and-exceptions.md)). The `Result`s handlers return go in `UseCases/<Aggregate>/<Name>Errors.cs`, not here.
8. **Specifications:** `Specifications/<Name>By<What>Specification.cs`. The one a write loads with includes every child it may change (a child most writes don't need gets a specification of its own, as `ShoppingListWithInvitationsSpecification`); read-only ones end with `.AsNoTracking()`.
9. **Persistence and tests:** a configuration, a migration and the Vogen converter ([persistence](persistence.md)); unit tests per method, `<Root><Method>` ([testing](testing.md)).

## Child entities
- Derive from `EntityBase<TSelf, TId>`, with their own Vogen id and the parent's id as a property (`ShoppingListItem.ShoppingListId`).
- **Only the root changes them:** the constructor and every mutator are `internal`, so code outside Core can't bypass the root's rules.

  `backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/ShoppingListItem.cs`:
  ```csharp
  internal void Rename(ShoppingListItemName name) => Name = name;
  ```
- A child belongs to exactly one root and is never loaded, saved or referenced on its own: no repository, specification or endpoint of its own outside the root's routes.

## Relations between aggregates
- **Reference another aggregate by its id only** (`ShoppingList.OwnerId : UserId`, `ShoppingListMember.UserId`, `ShoppingListInvitation.InvitationId`), never by a navigation property or a collection of the other root. Each aggregate is loaded and saved on its own, and a save never changes two aggregates, except where half of the change would be wrong: creating an invitation with its list's link, and accepting one, which adds a member (ADR 045).
- **A rule across aggregates** ("the invitation's list must still exist", "fill in the members' names") goes in the use case, which loads each through its own specification (`UsersByIdsSpecification`), or, when it's a real domain rule over several objects, in a domain service.
- **What happens on delete** is chosen per reference and written in the configuration with a comment (cascade from the owner, or keep a plain id that may dangle, as `ShoppingListItem.AddedBy` does) ([persistence](persistence.md#relations)).
- **A child that represents a relation** (a person on a list) is a child entity of the root that owns the relation (`ShoppingListMember` inside `ShoppingList`), with an idempotent add and a limit. So is a link to another aggregate that has its own life (`ShoppingListInvitation`, two ids and nothing else).

## Value objects
- **One primitive with an invariant** (a name, a note, an id) → a Vogen `readonly partial struct` with `public const int MaxLength`, a `Validate` that returns `Validation.Invalid("<message for the user>")`, and a `NormalizeInput` when input is trimmed. The converter goes in `VogenEfCoreConverters` ([persistence](persistence.md)).

  `backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/ShoppingListName.cs`:
  ```csharp
  [ValueObject<string>(conversions: Conversions.SystemTextJson)]
  public readonly partial struct ShoppingListName
  {
      public const int MaxLength = 100;

      private static Validation Validate(in string value)
  // ...
      private static string NormalizeInput(string input) => input?.Trim() ?? string.Empty;
  ```
- **Several values that belong together** (an amount and its currency) → an immutable `sealed class : ValueObject` with a private constructor, behavior (`Add`, `Times`) and a `Create` that throws an `ArgumentException` for an invalid value (ADR 045). Never a `Result`: Core doesn't reference them.

  `backend/src/Cartly.Core/ValueObjects/Money.cs`:
  ```csharp
  public sealed class Money : ValueObject
  // ...
  public static Money Create(decimal amount, Currency currency)
  ```
- **A value a user gives that the request validator can't fully check** → a `TryCreate` beside `Create`: a `bool` with the value as an `out` parameter (`[NotNullWhen(true)]`), which builds the value and turns the constructor's `ArgumentException` into `false`, and no message; the handler returns the `Error`. Add it only when a handler needs it (`ExchangeRate` has none). `Create` is for values already known to be valid: stored ones, seed data, tests.
- Value objects used by one aggregate live in its folder; shared ones in `Core/ValueObjects/`, one file each (namespace `Cartly.Core.ValueObjects`). Don't wrap a plain string with no rule.

## Enumerations (ADR 019)
- **A plain `enum` by default** (`ShoppingListRole`), next to its aggregate.
- **A SmartEnum only when each value carries data or behavior** (`Currency` with its minor units, `MeasurementUnit` with `AllowsFraction`), in `Core/Enumerations/` when shared, stored by name (`EnumEfCoreConverters`).
- Renaming a value is a data migration and an API change.

## Domain events
- `Events/<Fact>Event.cs`: a record of a past fact that something else reacts to, carrying ids (not whole entities, not personal data or secrets it doesn't need; never log one that carries them), declared `: DomainEventBase` (Redakas.SharedKernel's, a Mediator `INotification`; ADR 041). Register it in the method that makes the fact true (`Invitation.Create` registers `InvitationCreatedEvent`); it's published after `SaveChanges` succeeds.
- Handlers: `Handlers/<Fact>EventHandler.cs`, in Core only, using only repositories, Core ports and `ILogger<T>` (`ConventionTests.DomainEventHandlers_LiveInCore`). An email that follows a change is sent here (`InvitationCreatedEventHandler`, ADR 046). Best-effort: a failing handler is logged and never fails the request. Work that must happen isn't an event handler's job.
- Add an event only when something reacts to it.

## Domain services
Follow this order, and stop at the first that fits (ADR 029):
1. **The aggregate root,** or an entity inside it, when the behavior belongs to one object (`ShoppingList.AddItem`).
2. **A value object** when it's about that value's own data (`Money.Add`, `Quantity.Create`).
3. **A domain service** only for a genuine domain operation, a business rule or calculation, that involves several domain objects and belongs naturally to none of them. Complex logic is not a reason, and neither is making an entity smaller.

When one is warranted:
- **Place and name:** `Core/Services/` in `backend/src/Cartly.Core` (create the folder with the first one), `<Name>.cs`, named for the operation in the domain's language (a policy or a calculation, `ListMergePolicy`), not `<Aggregate>Service` or `<Aggregate>Manager`.
- **Shape:** stateless; domain objects come in as arguments; a value or a `Result` comes out. It may change the aggregates it's given only through their public methods.
- **Dependencies:** preferably none, which makes it a `static` class or one created with `new`. A Core abstraction (`IRepository<T>`, from Redakas.SharedKernel, or a port in `Core/Interfaces`) only when the operation genuinely needs data beyond its arguments. Never `DbContext`, HTTP, email, Identity or anything from Infrastructure (`LayerDependencyTests`).
- **No interface by default.** Add `I<Name>` only for a real second implementation or a dependency that must be inverted; substituting it in tests isn't a reason when it's pure.
- **With dependencies:** kept in `private readonly` fields, registered as scoped in `InfrastructureServiceExtensions`.
- **Not a domain service:**
  - ordinary orchestration (load, authorize, save, invalidate the cache, send email), which stays in the UseCases handler, even when several handlers share a step;
  - domain event handlers and other classes that merely live in Core;
  - Ardalis's `DeleteContributorService` style, which mixes orchestration into a "domain" service; Cartly keeps that in UseCases.

## Rules
- Core references no other project, only the libraries it declares (Redakas.SharedKernel, GuardClauses, SmartEnum, Specification, Vogen, `Mediator.Abstractions` for events, the logging abstractions). Never EF Core, ASP.NET Core or UseCases.
- No public setter, public constructor of a child, or public collection that bypasses the root.
- The domain checks its own invariants even when a request validator repeats them.
- `User` is the profile; credentials belong to the Identity account, never to the aggregate.
- Explicit null checks; no `x is { } y`.

## Checklist
- [ ] The behavior is in the first place that fits: root, value object, then (rarely) a domain service.
- [ ] Private setters, `internal` child mutators, a private EF constructor and a static `Create`.
- [ ] Methods return `void`, and refusals throw a `DomainException` from `Exceptions/`.
- [ ] Other aggregates referenced by id only.
- [ ] Unit tests for each method's success and each refusal; `dotnet test tests/Cartly.UnitTests` and `tests/Cartly.ArchitectureTests`.
