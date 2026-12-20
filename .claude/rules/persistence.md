---
paths:
  - "backend/src/Cartly.Infrastructure/**"
---

# Persistence: tables, configurations, relations, migrations

Extends [AGENTS.md](../../AGENTS.md) §2, §4 (query services) and §6; when they disagree, AGENTS.md wins. Decisions: ADR 004 (Postgres), ADR 005 (Vogen), ADR 020 and 024 (concurrency). Background: [EF Core and Postgres](../../docs/content/stack/ef-core-and-postgres.md). The domain side of each step is in [domain model](domain-model.md).

## When this applies
Mapping a new aggregate, entity or value object; adding a relation, column, index or query service; writing a migration; adding an Infrastructure adapter.

## Steps: mapping a new aggregate
1. **A `DbSet`** on `ApplicationDatabaseContext` for the root only (`public DbSet<ShoppingList> ShoppingLists => Set<ShoppingList>();`). Children are reached through the root.
2. **The Vogen converters:** add `[EfCoreConverter<NewId>]` (and one per new Vogen primitive) to `backend/src/Cartly.Infrastructure/Data/Converters/VogenEfCoreConverters.cs`. SmartEnums go in `EnumEfCoreConverters.cs`, stored by name.
3. **One configuration per entity,** `Data/Configurations/<Entity>Configuration.cs`, `IEntityTypeConfiguration<T>`:
   - **The table:** `builder.ToTable("<snake_case_plural>")`, always explicit; a child's table is prefixed with its root (`shopping_list_items`, `shopping_list_members`). Columns are snake_case by convention (`EFCore.NamingConventions`); name them only for complex types (`unit_price_amount`) or when the convention's name is wrong.
   - **The id:** `ValueGeneratedNever().HasVogenConversion()` for an id the app makes (UUIDv7: lists, items, invitations), `ValueGeneratedOnAdd().HasVogenConversion()` for a database identity (`users`). A comment says which and why.
   - **Lengths from the domain:** `HasMaxLength(ShoppingListName.MaxLength)`, never a literal. Constants with no domain home live in `DataSchemaConstants` (`DefaultEnumNameLength`).
   - **Nullable Vogen properties** use the named converter, since `HasVogenConversion()` is for non-null ones: `.HasConversion<VogenEfCoreConverters.StoreNameEfCoreValueConverter>()`.
   - **Value objects with several values** are complex types (`ComplexProperty`, columns named `<property>_<part>`); `OwnsOne` only where EF needs it (`User.PhoneNumber`).
   - **Computed properties** are ignored (`builder.Ignore(list => list.Totals)`) or stored on purpose for SQL (`line_total`), with a comment.
   - **Concurrency:** an `IHasOptimisticLock` root marks `Version` with `IsConcurrencyToken()` (checked by `OptimisticLockEntitiesUseTheirVersionAsConcurrencyToken`).
   - **Indexes** on every foreign key a query filters by, and on columns lists are sorted or looked up by.
4. **The migration** (below), then the integration tests.

`backend/src/Cartly.Infrastructure/Data/Configurations/ShoppingListConfiguration.cs`:
```csharp
builder.ToTable("shopping_lists");

// The application makes the ids (UUIDv7), so EF must not treat a set id as an existing row.
builder.Property(list => list.Id).ValueGeneratedNever().HasVogenConversion();
```

## Relations
**A child of the aggregate:** a navigation from the root only, a foreign key on the child, cascade delete, and field access so EF fills the private list:

`backend/src/Cartly.Infrastructure/Data/Configurations/ShoppingListConfiguration.cs`:
```csharp
builder
    .HasMany(list => list.Items)
    .WithOne()
    .HasForeignKey(item => item.ShoppingListId)
    .OnDelete(DeleteBehavior.Cascade);
builder.Navigation(list => list.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
```

**Another aggregate:** a foreign key with no navigation on either side (`HasOne<Other>().WithMany()`), so the database keeps the reference valid while the domain holds only the id. Choose the delete behavior deliberately and say why in a comment:

`backend/src/Cartly.Infrastructure/Data/Configurations/ShoppingListConfiguration.cs`:
```csharp
// Deleting a user deletes the lists they own.
builder.Property(list => list.OwnerId).HasVogenConversion().IsRequired();
builder
    .HasOne<User>()
    .WithMany()
    .HasForeignKey(list => list.OwnerId)
    .OnDelete(DeleteBehavior.Cascade);
```

- **Cascade** when the row means nothing without the other aggregate (a list without its owner, a membership without its user, a list's link without its invitation). A cascade only reaches rows that hold the key: deleting a list deletes its links, and the use case deletes the invitations.
- **No foreign key, a plain id** when the row must outlive the other aggregate (`ShoppingListItem.AddedBy`/`CheckedBy`: an item stays when its author leaves, shown as a former member), with a comment.
- **A join entity** (a person on a list) is a child of the aggregate that owns the relation, with a composite key (`HasKey(member => new { member.ShoppingListId, member.UserId })`), not a many-to-many skip navigation.
- Never a navigation from one root to another, and never `Include` across aggregates.

## Query services
For lists, pages and read models that don't need the aggregate (AGENTS.md §4):
- The interface is in the use case's folder (`IListShoppingListsQueryService`); the class is `Data/Queries/<Name>QueryService.cs`, registered as scoped in `InfrastructureServiceExtensions`, keeping the context in `private readonly ApplicationDatabaseContext _db = db;`.
- `FromSqlRaw` selects **every mapped column** by its snake_case name and filters with `WHERE`; input goes only through `{0}` placeholders, never interpolated. Ordering, paging, the DTO projection and the count are LINQ on top, with a stable order: the entity's `ApplyOrdering(sort)` extension (`Data/Queries/UserQueryExtensions.cs`), which ends with the id.
- `AsNoTracking()`, the request's `CancellationToken`, and a bounded page size.

## Migrations
1. From `backend/`:
   ```bash
   dotnet ef migrations add <PascalCaseName> --project src/Cartly.Infrastructure --startup-project src/Cartly.Web -o Data/Migrations
   ```
2. **Read the generated code:** table and column names, types and lengths, the delete behaviors, the indexes. A non-null column added to an existing table gets a `defaultValue` from EF to fill old rows: drop it in the same migration unless the model declares that default.
3. `dotnet csharpier format .` (migrations are generated unformatted).
4. `dotnet test tests/Cartly.IntegrationTests --filter "FullyQualifiedName~MigrationDrift"`: it fails when the model and the migrations disagree.

Never edit an applied migration; add a new one. Never rename a table or column without a migration that keeps the data.

## The save pipeline
- Interceptors run in their registration order: `TimestampInterceptor` (timestamps, and the root's `UpdatedAtUtc` when only a child changed), `OptimisticLockInterceptor` (raises `Version` on every save that changes the aggregate), `EventDispatchInterceptor` (publishes domain events after the save). Keep that order when adding one.
- A save that loses a race throws EF Core's `DbUpdateConcurrencyException`, which `ConcurrencyConflictMiddleware` (Web) answers with 409 ([results and exceptions](results-and-exceptions.md)). Never name an EF or Npgsql exception type in UseCases.
- Code that opens its own transaction runs it inside `Database.CreateExecutionStrategy().ExecuteAsync(...)` (Aspire's retrying strategy); a single `SaveChanges` needs nothing.

## Other adapters
- A class that talks to the outside world implements a port (`Core/Interfaces` or `UseCases/Interfaces`), lives in the folder for its concern (`Email/`, `Identity/`, `Caching/`), keeps its dependencies in `private readonly` fields, and is registered behind the interface only.
- Its settings are an options class validated at startup ([backend conventions](backend-conventions.md#options)).
- Only Infrastructure uses ASP.NET Core Identity, EF Core, Npgsql, MailKit and StackExchange.Redis.

## Checklist
- [ ] Explicit snake_case plural table; lengths from domain constants; ids generated as the domain intends.
- [ ] Converters registered; nullable Vogen properties use the named converter.
- [ ] Every foreign key has a chosen, commented delete behavior and an index if queried.
- [ ] Migration reviewed, formatted, and `MigrationDrift` passes.
- [ ] Integration tests for new queries and constraints (`BaseEfRepoTestFixture`), marked `RequiresDocker`.
