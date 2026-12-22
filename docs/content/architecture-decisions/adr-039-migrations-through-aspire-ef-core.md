---
title: "ADR 039: Migrations through Aspire's EF Core integration"
weight: 390
---

# ADR 039: Migrations through Aspire's EF Core integration

## Status
Accepted. Supersedes [ADR 034]({{< relref "architecture-decisions/adr-034-migrations-in-a-worker" >}}). For now the AppHost adds the migrations only when publishing; locally the API migrates the database on startup, until an Aspire release after 17.0.2 (planned: 17.1) includes [microsoft/aspire#20198](https://github.com/microsoft/aspire/pull/20198) (see Consequences).

## Context
ADR 034 put the migrations in a worker of our own, `Cartly.MigrationService`, and chose it over Aspire's `AddEFMigrations()` (`Aspire.Hosting.EntityFrameworkCore`). The worker is a project to keep, an image to build and push, and a second registration of the database context. `AddEFMigrations()` runs EF Core's own tools instead: `dotnet ef database update` locally, and a [migration bundle](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying#bundles) in a container when publishing, which is the form EF Core's docs recommend for deployments. A spike on 2026-12-11 checked what ADR 034 left open:
- The published Compose file keeps the guarantee: `web` waits for `migrations` with `depends_on: condition: service_completed_successfully`, and `migrations` gets `restart: "no"`.
- The bundle creates a missing database, applies the migrations, and does nothing on a second run.
- EF's tools found the context by running the API's `Program.cs`, which needs settings that publishing doesn't have (the connection string), so the bundle couldn't be built.
- The generated Dockerfile's base image fell back to .NET 10's runtime (Aspire 17.0.1 writes it without the framework the bundle was built for), and Cartly targets .NET 11.
- In run mode, the API started without its `WithReference` environment and crashed: Aspire issue [#18860](https://github.com/microsoft/aspire/issues/18860), fixed after 17.0.1.

Alternatives: keep the worker (ADR 034), or publish a SQL script (`PublishAsMigrationScript()`) and run it by hand, which adds a manual step to every release.

## Decision
**The AppHost adds the migrations to the API project with `AddEFMigrations()`, and deletes `Cartly.MigrationService`.**
- `api.AddEFMigrations("migrations").WithMigrationsProject(...)` points at `Cartly.Infrastructure`, which holds the migrations; the API is the startup project.
- `RunDatabaseUpdateOnStart()` applies them in run mode; `PublishAsMigrationBundle(publishContainer: true, baseImage: "mcr.microsoft.com/dotnet/runtime:11.0")` publishes the bundle as the `migrations` image, pushed and tagged like the others; `PublishAsDockerComposeService` sets `restart: "no"`.
- `api.WaitForCompletion(migrations)` holds the API back, as before.
- `ApplicationDatabaseContextFactory` (Infrastructure, `IDesignTimeDbContextFactory`) builds the context for EF's tools without starting the API: Npgsql and snake_case, as `AddApplicationDatabase` registers it, from `ConnectionStrings__cartly` or a placeholder for commands that don't connect. It retries on failure, since Compose starts the bundle as soon as Postgres has started, not when it accepts connections.
- The API still migrates on startup in Development, or with `Database:ApplyMigrationsOnStartup`, and still seeds in Development.

## Consequences
- No migrations project, and a migrations image that holds only the bundle.
- The model is described twice: `AddApplicationDatabase` for the app, the factory for the tools. A change to one (a convention, a provider option) has to be made in both; `MigrationDrift` catches a model they'd disagree on.
- Run mode and publish mode work differently (the tool locally, the bundle on the server), so a problem in the bundle shows only when publishing.
- No "Migrating database" trace or log lines of our own; the bundle's output is EF's.
- Seeding can't move into the migration step (ADR 034's plan); it stays in the API.
- `Aspire.Hosting.EntityFrameworkCore` is a preview package.
- Until an Aspire release includes the fix for #18860, an API that waits for the migrations resource can't start in run mode, so the AppHost declares the resource only in publish mode.
