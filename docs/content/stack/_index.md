---
title: "The stack"
weight: 50
---

# The stack

The tools and libraries Cartly is built on, and how Cartly uses each one. The [Guides]({{< relref "guides" >}}) show how to build something here; these pages explain what you're building on. The ADRs record why each tool was chosen, so these pages link to them instead of repeating them.

The main tools each get a page with the same sections:
- **Overview:** what the tool is.
- **Why Cartly uses it:** the decision and its ADR.
- **Configuration:** where it's registered and configured.
- **Usage in Cartly:** how the code uses it, with short snippets.
- **Project conventions:** what contributors should do.
- **Gotchas and limitations:** what to be careful about, including what Cartly avoids on purpose.
- **Further reading.**

Security points are called out wherever they come up.

| Page | What it covers |
|---|---|
| [FastEndpoints]({{< relref "stack/fastendpoints" >}}) | The HTTP API: one class per endpoint, request validation, results as problem details |
| [OpenAPI and the API contract]({{< relref "stack/openapi" >}}) | The OpenAPI document, Scalar, the committed `v1.json` and the frontend's generated types |
| [Mediator]({{< relref "stack/mediator" >}}) | Commands, queries, their handlers, pipeline behaviors and domain events |
| [The domain toolkit]({{< relref "stack/domain-toolkit" >}}) | Results as C# unions, SmartEnum, GuardClauses, Specification and Vogen, and when to use a result or an exception |
| [EF Core and PostgreSQL]({{< relref "stack/ef-core-and-postgres" >}}) | Persistence: the model, interceptors, concurrency, migrations, raw SQL reads |
| [Identity and authentication]({{< relref "stack/identity-and-authentication" >}}) | Accounts, the session cookie, bearer tokens, CSRF and permissions, as one design |
| [HybridCache and Redis]({{< relref "stack/hybridcache-and-redis" >}}) | Caching query results, invalidating them, and what's safe to cache |
| [Email]({{< relref "stack/email" >}}) | The RabbitMQ queue, MailKit, the templates, Mailpit locally and an SMTP provider in production |
| [Observability]({{< relref "stack/observability" >}}) | Logs, traces and metrics: `ILogger<T>`, Serilog, OpenTelemetry and the Aspire dashboard |
| [.NET Aspire]({{< relref "stack/aspire" >}}) | Running everything locally, and publishing to Docker Compose |
| [The gateway (YARP)]({{< relref "stack/gateway" >}}) | Cartly's entry point behind the shared nginx: routing `/api` and the SPA, security headers |
| [The frontend]({{< relref "stack/frontend" >}}) | Angular, Spartan and Tailwind, Signal Forms, TanStack Table, Vitest and the lint checks |
| [Testing]({{< relref "stack/testing" >}}) | The five test projects and the libraries they use |
| [CI and tooling]({{< relref "stack/ci-and-tooling" >}}) | The SDK pin, local tools, formatters and analyzers, the workflows and the checks they run |

## Every package, by concern
The versions live in `backend/Directory.Packages.props` (central package management), `backend/.config/dotnet-tools.json` (local tools) and `frontend/package.json`, so they aren't repeated here.

| Concern | Packages | Covered in |
|---|---|---|
| API | FastEndpoints, FastEndpoints.Swagger, Scalar.AspNetCore | [FastEndpoints]({{< relref "stack/fastendpoints" >}}), [OpenAPI]({{< relref "stack/openapi" >}}) |
| Application | Mediator.Abstractions, Mediator.SourceGenerator | [Mediator]({{< relref "stack/mediator" >}}) |
| Domain | C# 15 unions (results), Ardalis.SmartEnum, Ardalis.GuardClauses, Ardalis.Specification, Vogen | [The domain toolkit]({{< relref "stack/domain-toolkit" >}}) |
| Data | Microsoft.EntityFrameworkCore (and .Relational, .Design), Npgsql.EntityFrameworkCore.PostgreSQL, EFCore.NamingConventions, Ardalis.Specification.EntityFrameworkCore, Aspire.Npgsql.EntityFrameworkCore.PostgreSQL | [EF Core and PostgreSQL]({{< relref "stack/ef-core-and-postgres" >}}) |
| Security | Microsoft.AspNetCore.Identity.EntityFrameworkCore, Microsoft.AspNetCore.Authentication.JwtBearer, plus ASP.NET Core's Data Protection, antiforgery and rate limiting | [Identity and authentication]({{< relref "stack/identity-and-authentication" >}}) |
| Caching | Microsoft.Extensions.Caching.Hybrid, Aspire.StackExchange.Redis.DistributedCaching | [HybridCache and Redis]({{< relref "stack/hybridcache-and-redis" >}}) |
| Email | Aspire.RabbitMQ.Client, Aspire.Hosting.RabbitMQ, MailKit, CommunityToolkit.Aspire.Hosting.MailPit | [Email]({{< relref "stack/email" >}}) |
| Observability | Microsoft.Extensions.Logging.Abstractions, Serilog.AspNetCore, OpenTelemetry (Extensions.Hosting, Exporter.OpenTelemetryProtocol, Instrumentation.AspNetCore, .Http, .Runtime) | [Observability]({{< relref "stack/observability" >}}) |
| Hosting | Aspire.Hosting.* (PostgreSQL, Redis, JavaScript, Dotnet, Docker, Yarp), Microsoft.Extensions.ServiceDiscovery, Microsoft.Extensions.Http.Resilience | [.NET Aspire]({{< relref "stack/aspire" >}}), [The gateway]({{< relref "stack/gateway" >}}) |
| Tests | xunit.v3, xunit.runner.visualstudio, Microsoft.NET.Test.Sdk, coverlet.collector, Shouldly, NSubstitute, Testcontainers.PostgreSql, Testcontainers.Redis, Testcontainers.RabbitMq, Microsoft.AspNetCore.Mvc.Testing, Ardalis.HttpClientTestExtensions, Microsoft.Extensions.TimeProvider.Testing, Microsoft.Extensions.Diagnostics.Testing, NetArchTest.Rules, Aspire.Hosting.Testing, Microsoft.Playwright | [Testing]({{< relref "stack/testing" >}}) |
| Frontend | Angular 22 (and its CDK), Spartan (`@spartan-ng/brain`, the CLI), Tailwind CSS 4, TanStack Table, ng-icons (lucide), class-variance-authority, Vitest with jsdom, openapi-typescript, ESLint with angular-eslint and typescript-eslint, Prettier | [The frontend]({{< relref "stack/frontend" >}}) |
| Tooling | The .NET SDK (pinned in `global.json`), CSharpier, dotnet-ef and the Aspire CLI as local tools, Node 24 with npm 12 | [CI and tooling]({{< relref "stack/ci-and-tooling" >}}) |

**Transitive pins.** `CentralPackageTransitivePinningEnabled` makes every `PackageVersion` apply to transitive dependencies too, so an entry nothing references directly pins a version that would otherwise come from a package's own dependencies: Microsoft.Extensions.Options, Serilog, Serilog.Extensions.Logging, Serilog.Settings.Configuration and Serilog.Sinks.Console are such pins. Remove one once the packages that bring it in require that version themselves.
