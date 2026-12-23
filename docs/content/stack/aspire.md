---
title: ".NET Aspire"
weight: 55
---

# .NET Aspire

## Overview
[.NET Aspire](https://learn.microsoft.com/en-us/dotnet/aspire/) describes a distributed application in C#: its containers, projects and frontends, and how they connect. The **AppHost** is a small program that declares those resources. Running it starts them in dependency order, wires their connection strings and URLs into each other, and opens a **dashboard** with their logs, traces, metrics and endpoints.

**ServiceDefaults** is a shared project that every .NET service calls on startup, for the same telemetry, health checks, service discovery and HTTP resilience. **Publishing** turns the same description into deployment artifacts, here a Docker Compose file.

## Why Cartly uses it
Running Cartly locally means starting Postgres, Redis, an SMTP catcher, the API and the Angular dev server, each pointed at the others' addresses. The AppHost does that with one command, and keeps connection strings and ports out of `appsettings.json`.

The decision is [ADR 002]({{< relref "architecture-decisions/adr-002-aspire-orchestration" >}}), and HTTPS in development is [ADR 016]({{< relref "architecture-decisions/adr-016-https-in-development" >}}).

## Configuration
- **The topology:** `backend/src/Cartly.AppHost/AppHost.cs`. What differs between running and publishing is chosen by `builder.ExecutionContext.IsRunMode`.
- **The helpers:** `backend/src/Cartly.AppHost/Extensions/`, one class per concern: `FrontendExtensions` (`WithDevelopmentCertificate`) and `GatewayExtensions` (`WithSecurityHeaders`, `PublishOnLoopback`).
- **Service defaults:** `backend/src/Cartly.ServiceDefaults/Extensions.cs`. `AddServiceDefaults()` in the API's `Program.cs` adds OpenTelemetry (logs, traces, metrics, exported over OTLP to the dashboard), the default health checks, service discovery, and a standard resilience handler on every `HttpClient`. `MapDefaultEndpoints()` maps `/health` and `/alive`, in Development only.
- **The Aspire CLI:** a local tool in `backend/.config/dotnet-tools.json` (`dotnet tool restore`, then `dotnet aspire ...` from `backend/`), so `aspire do push` and `aspire publish` run the same version everywhere, `publish.yml` included. Running locally needs only `dotnet run --project src/Cartly.AppHost`.
- **The API's side:** it reads what the AppHost passes as ordinary configuration: `ConnectionStrings:cartly`, `ConnectionStrings:cache`, `ConnectionStrings:messaging`, `WebApp:Url`, `Mailserver:*`, `Authentication:Jwt:SigningKey` and `TokenHashing:Key`. Run outside Aspire, the same settings come from environment variables.

## Usage in Cartly

### The topology
This is what `AppHost.cs` and its `Extensions/` declare.

```mermaid
flowchart LR
    subgraph data["Data"]
        postgres[("postgres<br/>persistent container, data volume")]
        cartly[("cartly<br/>the application's database")]
        cache[("cache: Redis<br/>persistent container, data volume")]
        messaging[("messaging: RabbitMQ<br/>persistent container, data volume")]
    end

    migrations["migrations: AddEFMigrations on web<br/>a migration bundle, publish mode only"]
    web["web: Cartly.Web<br/>its https launch profile"]
    angular["angular: the Angular dev server<br/>npm ci, then npm start"]

    subgraph run["Run mode only: development tooling"]
        mailpit["mailpit<br/>SMTP catcher with a web UI"]
        devcert["development certificate<br/>HTTPS for ng serve"]
    end
    insight["Redis Insight<br/>browses the cache"]

    subgraph params["Parameters"]
        jwt[/"jwt-signing-key<br/>a generated secret"/]
        tokenkey[/"token-hashing-key<br/>a generated secret"/]
        webappurl[/"webapp-url<br/>publish mode"/]
        mailserver[/"mailserver-*<br/>publish mode"/]
    end
    compose["compose<br/>Docker Compose environment<br/>(the publishing target)"]

    postgres --- cartly
    migrations ==>|"WithReference + WaitFor"| cartly
    web ==>|"WaitForCompletion (publish mode)"| migrations
    web ==>|"WaitFor (run mode)"| cartly
    web ==>|"WithReference"| cartly
    web ==>|"WithReference + WaitFor"| cache
    web ==>|"WithReference + WaitFor"| messaging
    angular ==>|"WithReference + WaitFor"| web
    angular -->|"its https endpoint is<br/>WebApp__Url (run mode)"| web
    jwt -->|"Authentication__Jwt__SigningKey"| web
    tokenkey -->|"TokenHashing__Key"| web
    webappurl --> web
    mailserver --> web
    web -.->|"WaitFor, Mailserver__Hostname/Port"| mailpit
    devcert -.-> angular
    insight -.-> cache

    classDef tooling stroke-dasharray: 5 5
    class mailpit,devcert,insight tooling
```

How to read it:
- **Thick arrows** are runtime dependencies: `WithReference` passes the connection string or service URL, and `WaitFor` holds the resource back until the other is healthy. The API needs the database and the cache, and the Angular app's `/api` proxy needs the API. When published, `WaitForCompletion` holds the API back until `migrations` has exited successfully, so it never starts on an old schema; the Compose publisher writes it as `depends_on: condition: service_completed_successfully`. In run mode there is no `migrations` resource for now (see the gotcha below): the API waits for the database and migrates it itself on startup, as it does in Development.
- **Thin arrows** are values passed in as environment variables. The API builds the links in its emails from `WebApp__Url`, so it gets the Angular app's address.
- **Dashed boxes and arrows** are development tooling: Mailpit and the development certificate exist only in run mode, and Redis Insight is a browser for the cache that the API never uses.

In run mode, the API also gets an HTTP health check on `/health`, which reports Postgres. Since `angular` waits for `web`, the dev server starts only once the API can reach its database.

### The API resource
`backend/src/Cartly.AppHost/AppHost.cs`:
```csharp
var api = builder.AddDotnetProject("web", "../Cartly.Web/Cartly.Web.csproj");
// ...
api.WithEnvironment("Authentication__Jwt__SigningKey", jwtSigningKey)
    .WithEnvironment("TokenHashing__Key", tokenHashingKey)
    .WithReference(applicationDatabase)
    .WithReference(cache)
    .WaitFor(cache)
    .WithReference(messaging)
    .WaitFor(messaging);
// ...
    api.WaitForCompletion(migrations);
// ...
    api.WaitFor(applicationDatabase);
```

The project is declared first, because `AddEFMigrations()` hangs the migrations off it. How the API waits for its schema depends on the mode: when published it waits for the `migrations` resource, and locally it waits for the database and migrates it itself.

The API gets only what it reads and what depends on the composition: the signing key for its bearer tokens, the invitation tokens' hashing key, the three connection strings (Postgres, Redis and RabbitMQ), and, depending on the mode, `WebApp__Url` and the `Mailserver__*` settings. Its environment isn't passed: locally its one launch profile sets `Development`, and in a container ASP.NET Core defaults to `Production`. `jwt-signing-key` is a secret parameter with a generated default (44 characters, no symbols): Aspire generates it when running, and `aspire do prepare-compose` writes one into `.env` as `JWT_SIGNING_KEY` when it's empty. `token-hashing-key` (`TOKEN_HASHING_KEY`) works the same way.

### The RabbitMQ resource
`backend/src/Cartly.AppHost/AppHost.cs`:
```csharp
var messaging = builder
    .AddRabbitMQ("messaging")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithEnvironment("RABBITMQ_NODENAME", "messaging@localhost");
```

The queue the API sends its emails through ([Email]({{< relref "stack/email" >}})). RabbitMQ keeps its data in a folder named after its node, and the default name is the container's host name, which changes each time Compose recreates the container. The fixed name keeps the queued emails, in a data volume added right after, everywhere but on Azure. Run mode adds the management plugin: its web page, linked from the dashboard, shows the queues.

### The migrations resource
`backend/src/Cartly.AppHost/AppHost.cs`:
```csharp
IResourceBuilder<EFMigrationResource>? migrations = null;
// ...
    migrations = api.AddEFMigrations("migrations")
        .WithMigrationsProject("../Cartly.Infrastructure/Cartly.Infrastructure.csproj")
        .WithReference(applicationDatabase)
        .WaitFor(applicationDatabase)
        .RunDatabaseUpdateOnStart()
// ...
        .PublishAsMigrationBundle(
            publishContainer: true,
            baseImage: "mcr.microsoft.com/dotnet/aspnet:11.0"
        )
        .PublishAsDockerComposeService((_, service) => service.Restart = "no");
```

`AddEFMigrations()` (`Aspire.Hosting.EntityFrameworkCore`, a preview package) hangs the migrations off the API, the startup project that registers the context; the migrations themselves are in Infrastructure. It is declared in publish mode only, for now (see the gotcha below), but before the Angular app as before, since the Compose file lists services in declaration order and `deploy/server/deploy.sh` refuses a release whose Compose file differs from the server's; in run mode, `RunDatabaseUpdateOnStart()` would run `dotnet ef database update` (the repository's `dotnet-ef` tool) once the database is healthy. When publishing, `PublishAsMigrationBundle` builds an EF migration bundle into the `migrations` image, on the .NET 11 runtime image, pushed and tagged like `web`. The image is set explicitly: Aspire 17.0.1 derives its tag from the framework the bundle step reports, but writes the Dockerfile without it and falls back to .NET 10's. EF's tools build the context with `ApplicationDatabaseContextFactory` (`backend/src/Cartly.Infrastructure/Data/ApplicationDatabaseContextFactory.cs`), not the API's `Program.cs`, which needs settings publishing doesn't have. See [ADR 039]({{< relref "architecture-decisions/adr-039-migrations-through-aspire-ef-core" >}}).

**Gotcha:** up to Aspire 17.0.2, a project with `WaitForCompletion` on an `AddEFMigrations()` resource can start without the environment its `WithReference`s give it ([aspire#18860](https://github.com/microsoft/aspire/issues/18860)): the API fails its startup validation (`Mailserver needs a Hostname, a Port…`, since Mailpit's host and port are missing). Fixed upstream for 17.1 ([aspire#20198](https://github.com/microsoft/aspire/pull/20198)). Until a release has the fix, the AppHost declares the `migrations` resource in publish mode only, and locally the API migrates the database itself. After updating the Aspire packages to that release, move the resource back out of the publish branch and rerun `Cartly.AspireTests`.

### HTTPS in development
Every request is HTTPS, development included. The API uses its `https` launch profile. `WithDevelopmentCertificate` starts `ng serve` with the ASP.NET Core development certificate, and makes Node trust that certificate, so the dev server's `/api` proxy can verify the API's.

Each developer trusts the certificate once, with `dotnet dev-certs https --trust`. The dev container does it for you.

### The dashboard
Open the app from the dashboard: the `angular` resource's URL. Each resource's console output, structured logs, traces and metrics are there too, with links to Mailpit's inbox and Redis Insight. A signed-in request's trace carries `user.id`, and its logs a `UserId` scope, so you can filter by user.

### Publishing
`AddDockerComposeEnvironment("compose")` makes `aspire do prepare-compose` (or `aspire publish`) write a Compose file and `.env` files to `src/Cartly.AppHost/aspire-output/`. In publish mode:
- **The API** gets the `mailserver-*` and `webapp-url` parameters instead of Mailpit and the dev server's address, and trusts forwarded headers from the Compose network, whose subnet is the `compose-subnet` parameter (`ConfigureComposeFile`).
- **The images** (`web`, `migrations`, `angular`) go to the registry in the `registry-endpoint` and `registry-repository` parameters (`AddContainerRegistry`), tagged with `Deployment:ImageTag`, which publishing requires: the commit SHA, so a release can be rolled back.
- **`angular`** is the `ng build` output in Aspire's static-site container (`PublishAsStaticWebsite`), built on `node:24-slim`.
- **`gateway`** is Aspire's YARP container (`AddYarp`), the only service with a fixed host port: plain HTTP on the server's `127.0.0.1:8080` (`PublishOnLoopback`), behind the server's shared nginx, which terminates TLS. It routes `/api` to the API and everything else to the static site, and sets the security headers ([The gateway]({{< relref "stack/gateway" >}})).

The output has those, Postgres, Redis, RabbitMQ and the dashboard, with `web` starting only once `migrations` has completed successfully. [Deploying to production]({{< relref "guides/deploying" >}}) covers the rest: the server, settings, migrations and backups.

With `Deployment:Target=azure`, publishing writes Bicep for Azure Container Apps and a managed Postgres instead (`AzureExtensions`, [ADR 050]({{< relref "architecture-decisions/adr-050-azure-container-apps" >}})). [Deploying to Azure]({{< relref "guides/deploying#with-azure-container-apps" >}}) has the steps.

### Tests
`Cartly.AspireTests` starts the real AppHost through `Aspire.Hosting.Testing`, once per test run (`AppHostFixture`). `ThrowawayContainers` gives every container a session lifetime and no volumes, so a test run never touches your local data. See [Testing]({{< relref "stack/testing" >}}).

## Project conventions
- **Pass the API only what depends on the composition,** each value explicitly: connection strings (`WithReference`), the Angular app's address, and Mailpit's host and port. The API's own defaults live in its `appsettings*.json`. Never forward a whole configuration section.
- **A new backing service is a resource with a reference,** never a hard-coded address: add it in `AppHost.cs`, then `WithReference` and `WaitFor` it from the API.
- **Code that differs between running and publishing** goes behind `IsRunMode`, in an extension method in `Extensions/` when it's more than a line: in the class for its concern, or a new `<Concern>Extensions`.
- **The AppHost is for development and publishing,** not a production runtime. Production is the Compose output, the Azure one, or your own setup, behind a reverse proxy.

## Gotchas and limitations
> [!WARNING]
> **The publish output holds secrets.** `aspire do prepare-compose` writes the `jwt-signing-key`, `token-hashing-key` and `mailserver-password` parameters, and the generated Postgres, Redis and RabbitMQ passwords, into `.env` files under `aspire-output/`, which is gitignored. Copy them to the server, and never commit them. Keep the keys the server already has: a new signing key invalidates every bearer token, and a new hashing key every open invitation.

- **Persistent containers outlive the AppHost.** Postgres and Redis keep running, with their data, between runs. After pulling a change that rewrote the `InitialCreate` migration, delete the Postgres data volume.
- **Health probes are mapped only in Development,** so the AppHost adds the API's `WithHttpHealthCheck("/health")` in run mode only. Map probes deliberately before relying on them elsewhere ([Best practices]({{< relref "architecture/best-practices" >}})).
- **The registry and image tag APIs are experimental** (`ASPIRECOMPUTE003`, `ASPIREPIPELINES003`, suppressed around the publish-mode block).
- **Podman works,** with `ASPIRE_CONTAINER_RUNTIME=podman`.
- **The dev certificate APIs are experimental** (`ASPIRECERTIFICATES001`, suppressed where they're used). `ng serve` also needs npm's `--` separator before `--ssl` and the certificate's paths, or npm keeps the options for itself.
- **The AppHost is a plain `Microsoft.NET.Sdk` project** with `Aspire.Hosting.AppHost`, not the obsolete `Aspire.AppHost.Sdk` (ASPIRE012). It adds the services by path with `AddDotnetProject` and references no project, so there's no `Projects.Cartly_Web`. The Aspire tests use `Projects.Cartly_AppHost`, which the AppHost generates for itself.
- **The dashboard and DCP come from the Aspire CLI's bundle,** found when the AppHost builds. If `aspire` is on the PATH, the build uses it. Otherwise it runs `dnx aspire.cli@<the Aspire.Hosting.AppHost version>`, which comes with the .NET SDK, and that sets the bundle up in `~/.aspire` the first time. So a machine or CI job that only builds and tests needs no install step. The tool manifest's `aspire.cli` is for the commands (`dotnet aspire publish`, `do push`). The build doesn't use it, but it pins the same version. The MSBuild properties `AspireCliPath` and `AspireCliBundlePath` override where the build looks.
- **The AppHost and the Aspire tests have lock files,** like every project. The dashboard and DCP aren't NuGet packages any more but come from the CLI bundle, so no OS-specific package gets into them.

## Further reading
- [Aspire documentation](https://aspire.dev/): [app host](https://learn.microsoft.com/en-us/dotnet/aspire/fundamentals/app-host-overview), [service defaults](https://learn.microsoft.com/en-us/dotnet/aspire/fundamentals/service-defaults), [the dashboard](https://learn.microsoft.com/en-us/dotnet/aspire/fundamentals/dashboard/overview), [testing](https://learn.microsoft.com/en-us/dotnet/aspire/testing/overview).
- [Getting started]({{< relref "getting-started" >}}): running the AppHost the first time.
- [CORS and the single origin]({{< relref "guides/frontend#reaching-the-api" >}}): why the dev server proxies `/api`.
