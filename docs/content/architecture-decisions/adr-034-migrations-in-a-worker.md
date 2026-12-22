---
title: "ADR 034: Migrations run in a worker the API waits for"
weight: 340
---

# ADR 034: Migrations run in a worker the API waits for

## Status
Superseded by [ADR 039]({{< relref "architecture-decisions/adr-039-migrations-through-aspire-ef-core" >}}): Aspire's EF Core integration publishes a migration bundle, and `Cartly.MigrationService` is gone. Recorded after the fact; decided on 2026-12-06.

## Context
The API applied EF Core migrations itself on startup in Development. That's convenient for one developer, but in a deployment it means a bad migration stops the API from starting, two instances race to migrate, and the API needs permission to change the schema. With the Compose deployment ([ADR 033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}})), migrations needed a step of their own that finishes before the new API starts.

Alternatives considered (compared in [Migrations with Aspire]({{< relref "notes/migrations-with-aspire" >}})):
- **Aspire's `AddEFMigrations()`,** which runs EF's tools: `dotnet ef database update` locally, a script, a bundle or a bundle image when publishing. No code to own, and a script can be reviewed before it runs, but run mode and publish mode work differently, and seeding needs a home elsewhere.
- **A migration bundle run from CI.** Needs CI to reach the database.

## Decision
**`Cartly.MigrationService`, a worker project, applies the migrations and exits; the API waits for it.**
- It registers the context with Infrastructure's `AddApplicationDatabase`, as the API does, so both build the same model, and runs `MigrateAsync` inside the retrying execution strategy, which also waits out a Postgres that's still starting.
- A failure is recorded on its trace, logged, and ends the process with a non-zero exit code.
- The AppHost holds the API back with `WaitForCompletion(migrations)`, which becomes `depends_on: condition: service_completed_successfully` in the Compose file. The worker has no restart policy.
- The API still migrates on startup in Development, or when `Database:ApplyMigrationsOnStartup` is set, for running it without the AppHost. Seed data stays in the API, in Development only.

## Consequences
- The same code migrates locally and on the server, and the API never starts on an old schema.
- One more project and one more image to build and push.
- It runs on every `up`, even when nothing changed: one connection and one check.
- The SQL isn't reviewed as a script before it runs; review the migration's code and its generated `Up` instead.
- Moving the seed data into the worker is planned (`TODO.md`).
