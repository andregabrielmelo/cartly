---
paths:
  - "backend/src/Cartly.UseCases/**"
---

# Use cases: commands, queries and handlers

Extends [AGENTS.md](../../AGENTS.md) §4; when they disagree, AGENTS.md wins. Decisions: ADR 003 (Mediator), ADR 017 (caching), ADR 020 and 024 (concurrency), ADR 021 (sharing). Results and errors are in [results and exceptions](results-and-exceptions.md).

## When this applies
Adding or changing what the application does for one request. Model on `backend/src/Cartly.UseCases/ShoppingListItems/Add/` (a command on an aggregate with children), `ShoppingLists/Delete/` (owner-only, `If-Match`) and `Users/GetCurrent/` (a cached query).

## Steps
1. **Folder** `UseCases/<Feature>/<Verb>/`: `<Feature>` is the plural noun: the root's (`ShoppingLists`, `Users`, `Invitations`), a child collection with use cases of its own (`ShoppingListItems`, `ShoppingListMembers`; no repository of its own) or a feature without an aggregate (`Authentication`); `<Verb>` is only the verb (`Add`, `Create`, `GetCurrent`), the type inside keeps the full name (`AddShoppingListItemCommand`). The endpoint folder is the same.
2. **The message,** `<VerbNoun>Command.cs` or `<VerbNoun>Query.cs`: a `record` implementing `ICommand<Result<T>>` / `ICommand<Result>` for a change, or `IQuery<Result<T>>` for a read (CQS: a query changes nothing). Its properties are value objects and ids where the endpoint can build them safely (`ShoppingListId`, `ShoppingListItemName`), and raw primitives where building the value can fail (`decimal? Quantity`, built in the handler with `TryCreate`). An XML comment says what's not obvious (idempotency, who may call it).

   `backend/src/Cartly.UseCases/ShoppingListItems/Add/AddShoppingListItemCommand.cs`:
   ```csharp
   public record AddShoppingListItemCommand(
       ShoppingListId ListId,
       ShoppingListItemId? ItemId,
       ShoppingListItemName Name,
   // ...
   ) : ICommand<Result<ShoppingListDto>>;
   ```
3. **The handler,** `<VerbNoun>Handler.cs`: `public class <VerbNoun>Handler(deps...) : ICommandHandler<TCommand, Result<T>>` (or `IQueryHandler`), using the primary-constructor parameters directly. Dependencies: `IRepository<TRoot>`, a query service, `ICurrentUser`, `TimeProvider`, `HybridCache`, the ports in `UseCases/Interfaces` and `Core/Interfaces`. Never `DbContext`, EF Core or anything from Infrastructure or Web (`LayerDependencyTests`).
4. **The handler's body, in this order:**
   1. **Who is calling:** `var userId = currentUser.Id; if (userId is null) return AuthenticationErrors.NotSignedIn;`
   2. **Load** the aggregate through its specification (`FirstOrDefaultAsync(new ShoppingListByIdSpecification(id), cancellationToken)`), whole, children included.
   3. **Access:** hide what the caller may not see with the aggregate's `NotFound` (never 403, which would reveal it exists); refuse what they may see but not do with a `Forbidden` error on `<Aggregate>Errors` that names the action (`ShoppingListErrors.OwnerOnlyDelete`: "Only the list's owner can delete it."). A permission that overrides ownership is checked with `currentUser.HasPermission(Permission.X)`.
   4. **Preconditions** the request carries: `If-Match` through `ConcurrencyErrors.Matches` (412).
   5. **Build** values that can fail: `if (!Money.TryCreate(amount, list.Currency, out var price)) return ShoppingListErrors.ItemPriceInvalid(list.Currency);`. `Create` throws, so it's never for what a user sent (ADR 045).
   6. **Change** the aggregate through its methods. A refused rule throws a `DomainException`, which `DomainExceptionMiddleware` answers (ADR 032); don't catch it.
   7. **Save once:** `await repository.SaveChangesAsync(cancellationToken)` for a tracked aggregate (`AddAsync` for a new one, `DeleteAsync` to remove). A lost race throws (Web answers 409); don't catch it and don't retry (ADR 024).
   8. **After saving:** invalidate cache tags, publish an event that needs a database-assigned id, ask a port for an email.
   9. **Return** a DTO (`ShoppingListDto.From(list)`), never the aggregate.

   `backend/src/Cartly.UseCases/ShoppingListItems/Add/AddShoppingListItemHandler.cs`:
   ```csharp
   var userId = currentUser.Id;
   if (userId is null)
   {
       return AuthenticationErrors.NotSignedIn;
   }
   var list = await shoppingLists.FirstOrDefaultAsync(
       new ShoppingListByIdSpecification(command.ListId),
       cancellationToken
   );
   // Anyone on the list may change its items; someone not on it never learns it exists.
   if (list is null || list.RoleOf(userId) is null)
   {
       return ShoppingListErrors.NotFound;
   }
   // ...
   await shoppingLists.SaveChangesAsync(cancellationToken);
   return ShoppingListDto.From(list);
   ```
5. **Unit tests,** `<VerbNoun>HandlerHandle` in `Cartly.UnitTests/UseCases/<Aggregate>/`, one test per `Result` the handler returns ([testing](testing.md)).
6. **The endpoint** ([endpoints](endpoints.md)).

## Repository or query service?
- **`IRepository<TRoot>` + a specification** to load an aggregate, change it and save it, or to read one aggregate by id. Read-only specifications call `.AsNoTracking()`.
- **A query service** for read models: lists, pages, joins, projections, sums in SQL. The interface goes in the use case's folder (`ShoppingLists/List/IListShoppingListsQueryService.cs`), returns DTOs, and is implemented in `Infrastructure/Data/Queries/` ([persistence](persistence.md#query-services)).
- Don't add a repository method per query, and don't load whole aggregates to show a list.

## DTOs
- `<Name>Dto` records with a `static From(entity)` factory, in `UseCases/<Aggregate>/` when shared by several use cases (`ShoppingListDto`, `UserDto`), or in the use case's folder when only it returns one (`CurrentUserDto`).
- Value objects inside DTOs are fine (`UserId`, `UserName`); Web maps them to primitives.
- Fill in what the caller needs and nothing more. Write handlers may leave related names out (`withKnownUsers` on the frontend keeps them).

## Caching
- A query opts in by implementing `ICacheable`: `CacheKey` is `nameof` the query plus every value the result depends on (defaults filled in), `CacheTags` from `CacheTags`, and a `CacheProfile` when the default lifetimes don't fit. The handler has no cache code.

  `backend/src/Cartly.UseCases/Users/GetCurrent/GetCurrentUserQuery.cs`:
  ```csharp
  public record GetCurrentUserQuery(UserId UserId) : IQuery<Result<CurrentUserDto>>, ICacheable
  {
      public string CacheKey => $"{nameof(GetCurrentUserQuery)}-v3-{UserId.Value}";
  ```
- **Never cache a query whose handler authorizes per caller** (any shopping-list or invitation query): a hit skips the handler. Never cache a caller-dependent result under a key without the caller's id.
- **Every write that changes a cached result removes its tags** after saving, with `HybridCache.RemoveByTagAsync`:

  `backend/src/Cartly.UseCases/Users/Update/UpdateUserHandler.cs`:
  ```csharp
  await cache.RemoveByTagAsync(
      [CacheTags.User(user.Id), CacheTags.UserList],
      cancellationToken
  );
  ```

## Rules
- **Mediator only** (martinothamar/Mediator, source-generated), never MediatR. A handler never sends another command; shared steps are a private method, a specification or a domain method.
- **Domain event handlers don't live here** (they're in Core, `Handlers/`). An email that follows a change is sent by one, not by the use case (ADR 046). A reaction that needs a UseCases port (an account email through `IIdentityService`) is done by the use case itself, as `RegisterUserHandler` does.
- **Resource-based authorization lives here,** through `ICurrentUser`, checked against freshly loaded data every time.
- **No business rule** that belongs to an aggregate or value object; the handler orchestrates.
- **Async with the `CancellationToken`** passed to every call.
- **Log through `ILogger<T>`** only what an `Unexpected`/`Unavailable` error hides from the caller; never the command.
- **Constants** that aren't one aggregate's live in `UseCases/Constants/` (`PasswordConstants`, `PaginationConstants`).

## Checklist
- [ ] Folder and names match: `<VerbNoun>Command`/`Query`, `<VerbNoun>Handler`, same folder as the endpoint.
- [ ] `NotSignedIn`, `NotFound` (hidden) and `Forbidden` (named action) handled before any change.
- [ ] One save; `SaveChangesAsync` on a tracked aggregate, never `UpdateAsync`.
- [ ] Cache tags removed by every write that affects a cached query; no per-caller query cached.
- [ ] Unit tests for every result; `dotnet test tests/Cartly.UnitTests` and `tests/Cartly.ArchitectureTests`.
