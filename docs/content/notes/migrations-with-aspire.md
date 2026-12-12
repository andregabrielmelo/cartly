---
title: "Migrations with Aspire & EF Core"
weight: 10
---

# Migrations with Aspire & EF Core

An app that EF Core migrations keep up to date needs one step, before each release's API starts, that applies the pending migrations. With Aspire there are two ready-made ways to do it:
- **a migration worker:** a small project of your own that migrates and exits. Cartly used one until [ADR 039]({{< relref "architecture-decisions/adr-039-migrations-through-aspire-ef-core" >}}).
- **`AddEFMigrations()`:** Aspire's EF Core hosting integration, which runs EF's own tools for you. Cartly uses it (proposed).

This note compares the two, after Aspire's guide, [Apply EF Core migrations in Aspire](https://aspire.dev/integrations/databases/efcore/migrations/).

## Option 1: a migration worker (what Cartly did)

A worker service project (`Microsoft.NET.Sdk.Worker`) that references the project with the `DbContext` and its migrations. On start it migrates, then stops itself. The AppHost runs it like any other project and holds the API back until it has **exited successfully**.

Cartly's AppHost, before ADR 039:
```csharp
var migrations = builder
    .AddDotnetProject("migrations", "../Cartly.MigrationService/Cartly.MigrationService.csproj")
    .WithReference(applicationDatabase)
    .WaitFor(applicationDatabase);
// ...
var api = builder
// ...
    .WaitForCompletion(migrations);
```

`WaitForCompletion` works in both modes:
- **run mode:** it holds the API back;
- **publish mode:** it becomes `depends_on: migrations: condition: service_completed_successfully` in the Compose file, so `docker compose up` starts `web` only after `migrations` exits with code 0.

The worker (`MigrationWorker.cs` in `Cartly.MigrationService`, removed by ADR 039) follows the guide's shape: `ExecuteAsync` lists the steps, and each step is its own method. Where Cartly differs from the guide's sample:
- **The database registration:** it uses Infrastructure's `AddApplicationDatabase`, the same registration as the API (Npgsql, snake_case, Aspire's EF client integration), so both build the same model. The guide's `AddSqlServerDbContext` is the SQL Server equivalent.
- **The execution strategy:** it runs `MigrateAsync` inside Aspire's retrying strategy. That also waits out a Postgres that is still starting, since Compose starts the worker as soon as the Postgres container has started, not when it accepts connections.
- **Failure:** as in the guide, it records the exception on the trace and rethrows. The host logs it ("BackgroundService failed") and stops, and the unhandled exception ends the process with a non-zero exit code (134 on Linux). That exit code is what `WaitForCompletion` and `service_completed_successfully` read.
- **Tracing:** a "Migrating database" span, from the worker's `Migrations` activity source (registered in its `Program.cs`).
- **The database:** `MigrateAsync` creates a missing database first. On a server, where the AppHost (and `AddDatabase`'s creation) never runs, the worker is what creates `cartly`.
- **No seeding yet:** the API still seeds in Development. Moving it here is a `TODO` in the worker and in `TODO.md`.

In Compose, give the worker no restart policy (Docker's default, `no`). With `restart: unless-stopped`, Docker would start it again every time it exits, migrating over and over.

**Pros:**
- An ordinary project: debuggable, logged and traced like the rest, and it can seed, check or wait in plain C#.
- Works the same locally and in every deployment target.
- Only the worker needs schema permissions; the API doesn't migrate in production.

**Cons:**
- One more project, and one more image to build and push.
- It runs on every `up`, even when nothing changed. That's one connection and one check.

## Option 2: `AddEFMigrations()` (what Cartly does)

The `Aspire.Hosting.EntityFrameworkCore` package, in the AppHost, adds a migrations resource to the project that has the `DbContext`. No project of your own is needed:

```csharp
var db = builder.AddPostgres("pg").AddDatabase("appdb");
var api = builder.AddDotnetProject("api", "../Api/Api.csproj").WithReference(db);

var apiMigrations = api.AddEFMigrations("api-migrations")
    .WithReference(db)
    .WaitFor(db)
    .RunDatabaseUpdateOnStart()                       // run mode only
    .PublishAsMigrationBundle(publishContainer: true); // publish mode

api.WaitForCompletion(apiMigrations);
```

**Options on the resource:**
- `AddEFMigrations(name)` takes the resource's name. A second argument, the `DbContext`'s full type name, is needed only when the assembly has more than one context.
- `.WithMigrationsProject<Projects.Data>()` points at the project that holds the migrations, when it isn't the one with the `DbContext`. For Cartly that would be `Cartly.Infrastructure`.
- `.WithReference(db)` is the bundle's connection string, and `.WaitFor(db)` orders it after the database.

**In run mode,** `RunDatabaseUpdateOnStart()` runs `dotnet ef database update` when the AppHost starts. The resource moves through Pending (waiting for the database to be healthy), Running, then Finished, or FailedToStart on an error. It does nothing when publishing.

**In publish mode,** `aspire publish` writes one of these under `efmigrations/` in the output:
- `PublishAsMigrationScript()`: a SQL script, to review and run yourself, with `psql` or from CI;
- `PublishAsMigrationBundle()`: an EF Core [migration bundle](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying#bundles), a self-contained executable with only the migrations. Bundles are idempotent, so running one twice is safe;
- `PublishAsMigrationBundle(publishContainer: true)`: the bundle in a container image, deployed like any other service. `targetRuntime` defaults to `linux-x64`, and `baseImage` picks a different base.

**Don't let Compose restart the bundle container** once it has exited:
```csharp
apiMigrations.PublishAsDockerComposeService((_, service) => service.Restart = "no");
```
Azure Container Apps uses `PublishAsAzureContainerAppJob()` instead, and Kubernetes a `Job`.

**Pros:**
- No migration project to write or maintain.
- Publishing gives you a script or a bundle, the forms EF Core's docs recommend for production. A script can be reviewed before it runs.
- The bundle image holds only the migrations, not the app.

**Cons:**
- Running locally goes through `dotnet ef`: the tool, and EF's design-time setup, have to work on every machine that runs the AppHost.
- Seeding, or any other step after the migration, still needs code of your own: the API, or a worker after all.
- The guide doesn't show the API waiting on the bundle container in publish mode. Cartly's published Compose file does have it: `web` waits for `migrations` with `service_completed_successfully`, and `migrations` gets `restart: "no"`.
- It's a newer integration than the worker pattern, and still a preview package. Cartly's spike found three problems on Aspire 17.0.1:
  - EF's tools run the startup project's `Program.cs` to find the context, and Cartly's needs a connection string that publishing doesn't have. A design-time factory (`ApplicationDatabaseContextFactory`) fixes it, at the cost of describing the model twice.
  - The bundle's Dockerfile falls back to .NET 10's runtime image, without the framework the bundle was built for; a .NET 11 app sets `baseImage`.
  - In run mode, a project with `WaitForCompletion` on the migrations resource starts without its `WithReference` environment ([aspire#18860](https://github.com/microsoft/aspire/issues/18860)), fixed upstream after 17.0.1.

## Which one

| | Migration worker | `AddEFMigrations()` |
|---|---|---|
| Code to own | A small project | None; options in the AppHost |
| Run mode | The worker, as in production | `dotnet ef database update` |
| Publish mode | The worker's image | A SQL script, a bundle, or a bundle image |
| Seeding | In the same worker | Elsewhere |
| The API waits for it | `WaitForCompletion`, locally and in Compose | `WaitForCompletion`, locally and in Compose |
| Review the SQL before it runs | No | Yes, with the script |

Cartly kept the worker at first (ADR 034): one server, one API instance and Docker Compose, the same code locally and on the server, and a place for the seeding. [ADR 039]({{< relref "architecture-decisions/adr-039-migrations-through-aspire-ef-core" >}}) proposes `AddEFMigrations()` instead, for no project of its own and a migrations image with only the bundle; the seeding stays in the API. It waits for an Aspire release with the fix for #18860.

`AddEFMigrations()` with a bundle also fits when:
- you want migrations as an explicit, reviewable release step, run with `docker compose run --rm` before `up -d`, or from CI;
- or you want a smaller image with only the migrations.

`TODO.md` ("Automate the Compose release") already points that way.

## Further reading

- [Apply EF Core migrations in Aspire](https://aspire.dev/integrations/databases/efcore/migrations/): both options, the guide this note follows.
- [Applying migrations](https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying): EF Core's docs on scripts, bundles and migrating at runtime, and why runtime migration isn't for production.
- [EF Core and PostgreSQL]({{< relref "stack/ef-core-and-postgres" >}}) and [Aspire]({{< relref "stack/aspire" >}}): how Cartly configures them.
- [Deploying]({{< relref "guides/deploying" >}}): the `migrations` service in the Compose deployment.
