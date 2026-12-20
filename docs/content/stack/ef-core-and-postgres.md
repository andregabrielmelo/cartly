---
title: "EF Core and PostgreSQL"
weight: 30
---

# EF Core and PostgreSQL

## Overview
[Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/) is .NET's object-relational mapper. It tracks the entities you load, works out what changed, and writes those changes in one transaction when you call `SaveChanges`. It also builds the schema from the model and records schema changes as migrations.

[PostgreSQL](https://www.postgresql.org/) is the database. EF Core reaches it through the [Npgsql provider](https://www.npgsql.org/efcore/).

## Why Cartly uses it
- **EF Core** maps aggregates, value objects and strongly typed ids to tables, without SQL in the use cases.
- **Postgres** is free, and runs the same in a local container, in CI and on managed hosts ([ADR 004]({{< relref "architecture-decisions/adr-004-postgresql" >}})).
- **Tests use a real Postgres** in a container, not EF's in-memory provider, so unique indexes, cascades and raw SQL behave as in production ([ADR 006]({{< relref "architecture-decisions/adr-006-testing-strategy" >}})).

## Configuration
- **Registration:** `backend/src/Cartly.Infrastructure/InfrastructureServiceExtensions.cs`, with `AddDbContext` and `UseNpgsql(...).UseSnakeCaseNamingConvention()`, then Aspire's `EnrichNpgsqlDbContext`. That adds health checks, traces and metrics, and a retrying execution strategy.
- **The context:** `Infrastructure/Data/ApplicationDatabaseContext.cs`, an `IdentityDbContext`, so Identity's tables, Data Protection's keys and the domain's tables share one database and one migration history.
- **The model:** one `IEntityTypeConfiguration<T>` per entity in `Infrastructure/Data/Configurations/`, and converters registered once for the whole model in `Infrastructure/Data/Converters/`: `VogenEfCoreConverters` for the Vogen ids and primitives, and `EnumEfCoreConverters` for the SmartEnums, stored by name.
- **Migrations:** `Infrastructure/Data/Migrations/`. In the Compose deployment, the `migrations` resource (Aspire's `AddEFMigrations()`, a migration bundle) applies them and the API waits for it to finish (`WaitForCompletion`); locally the AppHost doesn't declare it yet ([Aspire]({{< relref "stack/aspire" >}}), the gotcha under the migrations resource). EF's tools build the context with `ApplicationDatabaseContextFactory` (`Infrastructure/Data`), never the API's `Program.cs`; keep it in step with `AddApplicationDatabase`. The API applies them itself on startup in Development, with or without the AppHost, or where `Database:ApplyMigrationsOnStartup` is set (`Web/Configurations/DatabaseConfigurations.cs`). The functional tests run the API in the `Testing` environment and migrate each test database themselves (`CustomWebApplicationFactory`), and the integration tests do the same per class (`BaseEfRepoTestFixture`). Both register the context with Infrastructure's `AddApplicationDatabase`, so they build the same model. Seed data only ever goes into a Development database, from the API.
- **The connection string** `cartly` comes from the AppHost in development and from the environment elsewhere.

## Usage in Cartly
**The repository.** Use cases never see EF Core. They use `IRepository<T>`, an [Ardalis.Specification]({{< relref "stack/domain-toolkit#ardalisspecification" >}}) repository over the context, and load aggregates with specifications that include their children.

A save that loses a race throws EF Core's `DbUpdateConcurrencyException`. UseCases never names it: it propagates, and Web answers it with a 409.

`backend/src/Cartly.Web/Middleware/ConcurrencyConflictMiddleware.cs`:
```csharp
catch (DbUpdateConcurrencyException) when (!context.Response.HasStarted)
{
    await ConcurrencyErrors.Changed.ToProblem().ExecuteAsync(context);
}
```

**Value objects as complex types.** An item's `Quantity` and `UnitPrice` are stored whole, as optional complex types, in the item's own row, with snake_case column names and the precision Cartly needs.

`backend/src/Cartly.Infrastructure/Data/Configurations/ShoppingListItemConfiguration.cs`:
```csharp
builder.ComplexProperty(
    item => item.Quantity,
    quantity =>
    {
        quantity.Property(q => q.Value).HasColumnName("quantity_value").HasPrecision(12, 3);
        quantity.Property(q => q.Unit).HasColumnName("quantity_unit");
    }
);
```

**Interceptors** run around every save. They're registered in this order:
1. `TimestampInterceptor` sets `CreatedAtUtc` and `UpdatedAtUtc` on entities that implement `IHasTimestamps`, and the list's `UpdatedAtUtc` when only an item or member changed.
2. `OptimisticLockInterceptor` raises the aggregate's `Version`.
3. `EventDispatchInterceptor` publishes domain events after the save succeeds.

The domain never sets timestamps or versions itself.

**Optimistic concurrency.** `ShoppingList.Version` is a concurrency token, so EF adds `WHERE version = <original>` to the list row's `UPDATE` and `DELETE`. The interceptor raises the version on every save that changes the aggregate, even when only an item inside it changed, so two people editing one list can't silently overwrite each other ([ADR 024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}})).

`backend/src/Cartly.Infrastructure/Data/Interceptors/OptimisticLockInterceptor.cs`:
```csharp
var version = entry.Property(nameof(IHasOptimisticLock.Version));
version.CurrentValue = (int)version.OriginalValue! + 1;
```

A losing write is a `DbUpdateConcurrencyException`, which `ConcurrencyConflictMiddleware` answers with a 409. The client reloads and decides again, and nothing retries.

**List reads with raw SQL.** Query services for list pages start from `FromSqlRaw`: every mapped column in snake_case, the filter and the search in its `WHERE`, and input only as `{n}` parameters. The search ignores case and accents with Postgres's `unaccent` extension (added by a migration, `HasPostgresExtension("unaccent")`) and `ILIKE`, its wildcards escaped by `SearchPatterns.Literal` ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}})). Ordering, paging and projection are composed in LINQ on top, so EF still translates them, and totals are summed in the database.

`backend/src/Cartly.Infrastructure/Data/Queries/ListShoppingListsQueryService.cs`:
```csharp
FROM shopping_lists
WHERE (
        owner_id = {0}
        OR id IN (SELECT shopping_list_id FROM shopping_list_members WHERE user_id = {0})
    )
  AND (
        {1} = ''
        OR unaccent(name) ILIKE '%' || unaccent({1}) || '%' ESCAPE '\'
        OR unaccent(coalesce(store, '')) ILIKE '%' || unaccent({1}) || '%' ESCAPE '\'
    )
```

Text sorts by the database's collation, which is linguistic in the official Postgres image: "Água" sorts among the "A"s, not after "Z".

**Check a query's plan before rewriting it.** A collection's aggregates in a LINQ projection (`list.Items.Count`, `list.Items.Sum(...)`) become one correlated subquery each, which is fast with an index on the foreign key. Measure them against realistic data before replacing them with SQL:
1. capture the command (`ToQueryString()`, or a `DbCommandInterceptor` in a throwaway integration test);
2. run it with `EXPLAIN (ANALYZE, BUFFERS)` after seeding and `ANALYZE`.

ADR 030 records the lists query's numbers and what they decided. If `unaccent(...) ILIKE` ever gets slow, `pg_trgm` with a GIN index on an immutable unaccent wrapper is the next step.

## Project conventions
- **Save a tracked aggregate with `SaveChangesAsync`.** Load it, call its methods, then `repository.SaveChangesAsync`.
- **A new value object gets its converter in `VogenEfCoreConverters`,** not in each entity's configuration. New entity ids made by the database use `ValueGeneratedOnAdd().HasVogenConversion()` (`UserId`); ids the application makes, the UUIDv7s of shopping lists, use `ValueGeneratedNever()`.
- **Raw SQL uses snake_case column names,** and only `{n}` parameters for input, never string concatenation.
- **After changing the model,** add a migration (`dotnet ef migrations add ...`, see CLAUDE.md), read the generated SQL, and run `dotnet csharpier format .`. `MigrationDrift`, an integration test, fails when the model and the migrations disagree.
- **Keep the database out of UseCases:** no `DbContext`, `IQueryable` or EF types there. The architecture tests forbid it.

## Gotchas and limitations
> [!WARNING]
> **Never call `UpdateAsync` on a tracked aggregate.** It calls EF's `Update()`, which marks every entity in the graph as modified, including new items whose ids the application already set. EF then issues `UPDATE`s for rows that don't exist instead of `INSERT`s. Load the aggregate, change it, and call `SaveChangesAsync`.

- **Transactions run inside the execution strategy.** Aspire's integration turns on EF's retrying execution strategy, which refuses a transaction opened by hand. Wrap one in `Database.CreateExecutionStrategy().ExecuteAsync(...)`. A single `SaveChanges` needs nothing, because EF already wraps it in a transaction.
- **snake_case everywhere.** `EFCore.NamingConventions` renames tables and columns (`UpdatedAtUtc` is `updated_at_utc`), so raw SQL with the C# names fails at runtime.
- **`FromSqlRaw` must return every mapped column** of the entity it materializes, or EF throws. Add a column to the `SELECT` when you add a property.
- **`LineTotalAmount` is stored only for SQL.** The item computes its line total in the domain. The column exists so list summaries can add totals up in the database; don't read it as the source of truth.
- **After pulling a change that rewrote `InitialCreate`,** delete the local Postgres data volume, because the migration history no longer matches.

## Further reading
- [EF Core documentation](https://learn.microsoft.com/en-us/ef/core/): [change tracking](https://learn.microsoft.com/en-us/ef/core/change-tracking/), [interceptors](https://learn.microsoft.com/en-us/ef/core/logging-events-diagnostics/interceptors), [concurrency conflicts](https://learn.microsoft.com/en-us/ef/core/saving/concurrency), [complex types](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-8.0/whatsnew#value-objects-using-complex-types), [connection resiliency](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency).
- [Npgsql EF Core provider](https://www.npgsql.org/efcore/).
- [EFCore.NamingConventions](https://github.com/efcore/EFCore.NamingConventions).
- [Adding a feature, step 3]({{< relref "guides/adding-a-feature#3-infrastructure-the-database" >}}): a configuration, a migration and a query service from scratch.
- [Concurrency]({{< relref "further-reading#concurrency" >}}) in Further reading.
