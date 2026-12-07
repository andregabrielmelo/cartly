---
title: "The stack"
weight: 17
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
| [FastEndpoints]({{< relref "stack/fastendpoints" >}}) | The HTTP API: one class per endpoint, request validation, OpenAPI |
| [Mediator]({{< relref "stack/mediator" >}}) | Commands, queries, their handlers, pipeline behaviors and domain events |
| [EF Core and PostgreSQL]({{< relref "stack/ef-core-and-postgres" >}}) | Persistence: the model, interceptors, concurrency, migrations, raw SQL reads |
| [.NET Aspire]({{< relref "stack/aspire" >}}) | Running everything locally, telemetry, and publishing to Docker Compose |
| [Gateway (YARP)]({{< relref "stack/gateway" >}}) | The production edge: TLS, routing `/api` and the SPA, security headers, compression and caching |
| [Identity and authentication]({{< relref "stack/identity-and-authentication" >}}) | Accounts, the session cookie, bearer tokens, CSRF and permissions, as one design |
| [HybridCache and Redis]({{< relref "stack/hybridcache-and-redis" >}}) | Caching query results, invalidating them, and what's safe to cache |
| [The domain toolkit]({{< relref "stack/domain-toolkit" >}}) | Ardalis.Result, SmartEnum, GuardClauses, Specification and Vogen |
| [Testing]({{< relref "stack/testing" >}}) | The six test projects and the libraries they use |

## Every package, by concern
The versions live in `backend/Directory.Packages.props` (central package management) and `frontend/package.json`, so they aren't repeated here.

| Concern | Packages | Covered in |
|---|---|---|
| API | FastEndpoints, FastEndpoints.Swagger, Scalar.AspNetCore | [FastEndpoints]({{< relref "stack/fastendpoints" >}}) |
| Application | Mediator.Abstractions, Mediator.SourceGenerator | [Mediator]({{< relref "stack/mediator" >}}) |
| Domain | Ardalis.Result, Ardalis.SmartEnum, Ardalis.GuardClauses, Ardalis.Specification, Vogen | [The domain toolkit]({{< relref "stack/domain-toolkit" >}}) |
| Data | Microsoft.EntityFrameworkCore, Npgsql.EntityFrameworkCore.PostgreSQL, EFCore.NamingConventions, Ardalis.Specification.EntityFrameworkCore, Aspire.Npgsql.EntityFrameworkCore.PostgreSQL | [EF Core and PostgreSQL]({{< relref "stack/ef-core-and-postgres" >}}) |
| Security | Microsoft.AspNetCore.Identity.EntityFrameworkCore, Microsoft.AspNetCore.Authentication.JwtBearer, plus ASP.NET Core's Data Protection, antiforgery and rate limiting | [Identity and authentication]({{< relref "stack/identity-and-authentication" >}}) |
| Caching | Microsoft.Extensions.Caching.Hybrid, Aspire.StackExchange.Redis.DistributedCaching | [HybridCache and Redis]({{< relref "stack/hybridcache-and-redis" >}}) |
| Email | MailKit, CommunityToolkit.Aspire.Hosting.MailPit | [Email](#email), below |
| Observability | Serilog (AspNetCore, Console, Settings.Configuration), OpenTelemetry (hosting, OTLP exporter, ASP.NET Core, HTTP and runtime instrumentation) | [Logging and telemetry](#logging-and-telemetry), below |
| Hosting | Aspire.Hosting.* (PostgreSQL, Redis, JavaScript, Dotnet, Docker), Microsoft.Extensions.ServiceDiscovery, Microsoft.Extensions.Http.Resilience | [.NET Aspire]({{< relref "stack/aspire" >}}) |
| Edge (production) | Yarp.ReverseProxy, Microsoft.Extensions.ServiceDiscovery.Yarp, plus certbot on the server | [Gateway (YARP)]({{< relref "stack/gateway" >}}) |
| Tests | xunit.v3, Shouldly, NSubstitute, Testcontainers, Microsoft.AspNetCore.Mvc.Testing, Ardalis.HttpClientTestExtensions, Microsoft.Extensions.TimeProvider.Testing, Microsoft.Extensions.Diagnostics.Testing, NetArchTest.Rules, Aspire.Hosting.Testing, Microsoft.Playwright | [Testing]({{< relref "stack/testing" >}}) |
| Frontend | Angular, Spartan, Tailwind CSS, TanStack Table, ng-icons (lucide), Vitest, openapi-typescript, ESLint, Prettier | [The frontend](#the-frontend), below |

## Tools without a page of their own

### Logging and telemetry
Every layer logs through `ILogger<T>` from Microsoft.Extensions.Logging. Core and UseCases see only its abstractions; Web picks the providers. Serilog writes to the console (`Web/Configurations/LoggerConfigs.cs`), and OpenTelemetry, set up by ServiceDefaults, exports the same logs, along with traces and metrics, to the Aspire dashboard.

Messages on hot paths, the ones that run on every request, are source-generated with `[LoggerMessage]` and grouped in one `LogMessages` class per project (`Web/Logging/LogMessages.cs`).

Nothing is redacted, so never log request objects or DTOs: commands carry passwords and tokens. [ADR 028]({{< relref "architecture-decisions/adr-028-logging-with-ilogger" >}}) has the rules, including when an `IsEnabled` check pays off.

### Email
MailKit sends the mail. `Infrastructure/Email/MimeKitEmailSender.cs` is the only class that talks SMTP, and a password only ever travels over TLS. Each email has a plain-text body and an HTML one, sent together as `multipart/alternative`. The wording lives in one template per email, under `Infrastructure/Email/Templates/`, and the HTML comes from one small layout there (`EmailLayout`), which HTML-encodes every value. There's no template engine and no provider-hosted templates ([ADR 031]({{< relref "architecture-decisions/adr-031-email-templates-without-an-engine" >}})).

In development, the AppHost starts Mailpit, which catches every email and shows it in a web UI, so nothing reaches a real inbox. Links in emails are built from the `WebApp:Url` setting, never from the request's `Host` header, which a client controls. A link that carries a code or token puts it in the fragment (`#code=…`), which browsers never send to a server.

### OpenAPI
FastEndpoints.Swagger generates the OpenAPI document from the endpoints, their XML comments and their `Summary`. Scalar shows it as a public reference page, `/api/scalar/v1` on the live site.

The document is committed as `backend/openapi/v1.json`, and the frontend's TypeScript types are generated from it. See [API Reference]({{< relref "api-reference" >}}).

### The frontend
- **Angular 22**, with standalone components and signals.
- **Signal Forms** for forms ([ADR 026]({{< relref "architecture-decisions/adr-026-signal-forms" >}})).
- **Spartan** components styled with **Tailwind CSS 4**, using only the theme's tokens ([ADR 025]({{< relref "architecture-decisions/adr-025-spartan-ui-and-theming" >}})).
- **TanStack Table** for data tables.
- **Vitest** for the specs.
- **openapi-typescript** for the API types.

The folder layout is [ADR 027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}}), and [The frontend guide]({{< relref "guides/frontend" >}}) covers configuration and API errors.
