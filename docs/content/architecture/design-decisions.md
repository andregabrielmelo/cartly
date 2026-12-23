---
title: "Goals & Design Decisions"
weight: 10
aliases:
    - "/design-decisions/"
---

# Goals

Cartly is an app for shopping lists: lists with items, quantities, units and prices, a running total, items checked off as they go in the cart, and lists shared with the people who shop together. It's also meant to stay easy to change as it grows, so its code is organized the same way everywhere:

- **A .NET backend in Clean Architecture,** where the domain model knows nothing about HTTP or the database.
- **An Angular frontend** that holds no credential and talks only to its own origin.
- **.NET Aspire** composing everything: the services you run locally, and the Docker Compose file the server runs.
- **One feature, one shape.** The shopping lists are the reference slice for a new aggregate, and `User` the one for accounts; [Adding a feature]({{< relref "guides/adding-a-feature" >}}) walks through it.
- **Every decision written down.** The _why_ of each choice is an [ADR]({{< relref "architecture-decisions" >}}); this page is the overview.

Cartly started from the simple variant of [dotnet-angular-aspire-template](https://github.com/andregabrielmelo/dotnet-angular-aspire-template). Its layering is based on [Ardalis' Clean Architecture template](https://github.com/ardalis/CleanArchitecture), whose own [design decisions](https://github.com/ardalis/CleanArchitecture/blob/main/docs/content/design-decisions.md) treat the layers in more depth. For the background:

- [Domain-Driven Design Fundamentals](https://www.pluralsight.com/courses/fundamentals-domain-driven-design)
- [SOLID Principles for C# Developers](https://www.pluralsight.com/courses/csharp-solid-principles)

# Where To Validate

Validation happens in two places by design:

- **Web:** each endpoint's FluentValidation validator checks the request's shape (missing, too long, not a number, an unknown unit) and answers 400 with the errors by field.
- **Core:** domain primitives (`UserName`, `ShoppingListName`, [Vogen](https://github.com/SteveDunn/Vogen) value objects with a `Validate` method), value objects (`Money`, `Quantity` and `EmailAddress`, whose `Create` throws for an invalid value; handlers check user input with `TryCreate`, [ADR 045]({{< relref "architecture-decisions/adr-045-value-objects-throw" >}})) and aggregates (`ShoppingList.AddItem` refuses a 501st item) enforce their own rules, so they can never exist in an invalid state, whoever calls them.

This is some duplication, but it's cheap, and it keeps the domain safe when the caller isn't an HTTP endpoint: a seed, a test, a future job. Who answers which failure, and with what, is in [The domain toolkit]({{< relref "stack/domain-toolkit" >}}) and [ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}}).

# Layers

Dependencies point inward, and `Cartly.ArchitectureTests` fails the build when one doesn't ([ADR 001]({{< relref "architecture-decisions/adr-001-clean-architecture-layering" >}})).

## Core

The domain model: aggregates (`UserAggregate`, `ShoppingListAggregate`, `InvitationAggregate`) with their specifications, events, event handlers and exceptions; shared value objects (`Money`, `Quantity`, `EmailAddress`) and smart enums (`Currency`, `MeasurementUnit`); and the ports to external resources (`Core/Interfaces`, such as `IEmailSender`).

It also holds the base types every layer shares, in two parts ([ADR 041]({{< relref "architecture-decisions/adr-041-a-small-shared-kernel-package" >}})):

- **From the `Redakas.SharedKernel` package**, shared with other projects and depending on `Mediator.Abstractions`, `Ardalis.Specification` and the logging abstractions: `EntityBase`, `ValueObject`, `IAggregateRoot`, `DomainException`, `IDomainEvent`, `DomainEventBase`, `HasDomainEventsBase`, the `IDomainEventDispatcher` port, Mediator's dispatcher (`MediatorDomainEventDispatcher`) and `IDomainEventHandler<T>`, the repository interfaces (`IRepository<T>`, `IReadRepository<T>`) and `Optional<T>`.
- **Cartly's own, in Core itself:** `IHasTimestamps` and `IHasOptimisticLock` (`Interfaces/`; the package keeps its own in `Redakas.EntityFrameworkCore`, which Core can't reference). There's no separate shared kernel project: every project that uses these types references Core anyway.

Core uses no results: its value objects and aggregates throw ([ADR 045]({{< relref "architecture-decisions/adr-045-value-objects-throw" >}}), [ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}})).

Its own dependencies are the `Redakas.SharedKernel` package, `Ardalis.GuardClauses`, `Ardalis.SmartEnum`, `Ardalis.Specification`, `Mediator.Abstractions` and Vogen; it references no other project.

## UseCases

One folder per use case, `<Aggregate>/<VerbNoun>/`, holding its command or query and its handler, dispatched through [Mediator](https://github.com/martinothamar/Mediator) (source-generated, not MediatR). Handlers load and save through `IRepository<T>` and read lists through query services; both, and the ports for the caller (`ICurrentUser`), accounts (`IIdentityService`), are interfaces here, implemented outside; emails go through Core's `IEmailSender`. It also holds the authorization smart enums (`Permission`, `Role`) and the ready-made errors handlers return (`ShoppingListErrors`, `AccountErrors`), which are results from the `Redakas.Results` package (`Result<T>`, `Result`, `Error`; [ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}})). It depends on Core, `Redakas.Results`, `Ardalis.SmartEnum` and HybridCache's abstraction, to drop cache entries after a write.

## Infrastructure

Everything that talks to the outside world: EF Core and Npgsql (the context, configurations, migrations, the repository, query services and save interceptors), ASP.NET Core Identity, HybridCache with Redis, and email over MailKit. It implements the interfaces of Core and UseCases, so nothing above it sees EF Core, Identity or Npgsql.

## Web

The ASP.NET Core entry point and composition root: one [FastEndpoints](https://fast-endpoints.com/) endpoint per folder with its request and validator (REPR: Request-Endpoint-Response, [ADR 023]({{< relref "architecture-decisions/adr-023-a-folder-per-endpoint" >}})), the Mediator pipeline behaviors (`LoggingBehavior`, `CachingBehavior`), the middleware that turns exceptions into problem details, `ICurrentUser`, rate limiting, antiforgery, the OpenAPI document with Scalar, and Serilog for the console next to OpenTelemetry's export.

## The hosts

`Cartly.AppHost` composes the services (Aspire), `Cartly.ServiceDefaults` gives each .NET service its telemetry, health checks and resilience, and the AppHost's `migrations` resource (`AddEFMigrations()`) applies the migrations before the API starts ([ADR 039]({{< relref "architecture-decisions/adr-039-migrations-through-aspire-ef-core" >}}), replacing the worker of [ADR 034]({{< relref "architecture-decisions/adr-034-migrations-in-a-worker" >}})). [The project map]({{< relref "guides/project-map" >}}) has the whole tree.

# When To Abstract

Clean Architecture should make change easier. It shouldn't make a simple database lookup pass through five layers of indirection. The codebase _supports_ each of these building blocks, but a feature only uses one when it buys something:

| Building block                                   | Add it when                                                                                                                                                                                               | Don't add it when                                                                                                                                                                   |
| ------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Interface**                                    | It sits on a layer boundary: UseCases or Core defines it and an outer layer implements it (`ICurrentUser`, implemented in Web; `IEmailSender`, in Infrastructure), or a real second implementation exists | It only wraps EF Core or another framework API and adds nothing to it, or it exists only so a class can be mocked                                                                   |
| **Repository + specification**                   | The write path loads an aggregate, changes it through domain methods and saves it (`ShoppingListByIdSpecification`), or several handlers reuse the same lookup                                            | It's a one-off read. Project straight to a DTO in a query service (`IListShoppingListsQueryService`) instead                                                                        |
| **Query service**                                | It's a read model, a projection, a join, pagination or hand-written SQL                                                                                                                                   | The handler needs the aggregate's behavior, so use the repository                                                                                                                   |
| **Domain service**                               | A domain rule spans several domain objects and belongs to none of them ([ADR 029]({{< relref "architecture-decisions/adr-029-domain-services" >}}))                                                       | The rule fits one aggregate or value object. Cartly has none yet                                                                                                                    |
| **Domain event**                                 | Another part of the system reacts to something that happened in the domain, and the aggregate shouldn't know who that is                                                                                  | It's only "save a record". `InvitationCreatedEvent`'s handler emails the invitation; the confirmation email is sent by the registration use case, which needs `IIdentityService` |
| **Mediator pipeline behavior** (`Web/Behaviors`) | It's a cross-cutting concern for every use case (`LoggingBehavior`), or for every message carrying a marker interface (`CachingBehavior` and `ICacheable`)                                                | It's logic for one feature. Put that in its handler                                                                                                                                 |

Every use case still goes through Mediator. That one seam stays uniform on purpose, so endpoints and tests dispatch the same way.

# Supported vs Required

A codebase should _support_ a capability without _requiring_ every feature to use it. Cartly leaves out what it doesn't need yet. The full template, [dotnet-angular-aspire-template](https://github.com/andregabrielmelo/dotnet-angular-aspire-template), has each of these built, tested and documented, ready to copy with its ADR:

- background jobs (Hangfire) and job management
- a transactional outbox and inbox, for work that must reliably follow a database change
- an audit log
- output caching (Cartly has HybridCache with Redis, ADR 017)
- file storage (S3, with Garage locally) and image processing
- URL-versioned endpoints
- Keycloak (OpenID Connect) with a backend for frontend and third-party sign-in
- log redaction and a global request timeout
- business metrics, and a larger browser test suite (Cartly has one journey, ADR 006)

A capability added later should stay **opt-in**: registered through one `Add<Capability>()` extension, with the app building and its tests passing without it, and no feature referencing its types unless that feature uses it.

# Transactions And Side Effects

What happens, and in what order, when a use case changes data and something else should follow.

**When changes commit.**

- A use case changes entities through `IRepository<T>`. `AddAsync` and `DeleteAsync` save at once; a write that changed a tracked aggregate calls `SaveChangesAsync` itself. With no explicit transaction, **each save is its own transaction**: it commits when it returns.
- Inside `Database.BeginTransactionAsync()`, nothing is visible to anyone else until `CommitAsync`, and a rollback undoes every save since the transaction began. EF's retrying execution strategy is on, so code that opens a transaction runs it inside `Database.CreateExecutionStrategy().ExecuteAsync(...)`.
- **A write saves once.** If someone else changed the aggregate in between, the save throws EF Core's `DbUpdateConcurrencyException`, the API answers 409, and nothing retries ([ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}})).

**Domain events are in-process and best-effort.**

- An entity registers one with `RegisterDomainEvent` (`Invitation.Create` registers `InvitationCreatedEvent`). `EventDispatchInterceptor` publishes it through Mediator **right after the save succeeds**, in the same request.
- **A failing handler then doesn't fail the request.** The change is already saved, so `MediatorDomainEventDispatcher` logs the error and the request carries on: a 500 for a committed write would invite the client to repeat it.
- **A use case can also publish an event itself** after saving, with `IMediator.Publish`, when the event needs an id the insert assigns. None does today. That publish isn't wrapped, so a failing handler fails the request, after the save.
- **Inside an explicit transaction, handlers run before the commit,** so they also run when it later rolls back.
- **Nothing retries them,** and a crash right after the commit loses them.

So a domain event handler that sends an email works, but the email can be lost before it reaches the queue. Once it's in RabbitMQ it waits there and is tried again ([ADR 049]({{< relref "architecture-decisions/adr-049-emails-through-rabbitmq" >}})). That's good enough for an invitation, since the owner always gets its link to share ([ADR 046]({{< relref "architecture-decisions/adr-046-emails-from-domain-event-handlers" >}})). The confirmation email is sent by the registration use case itself (it needs `IIdentityService`, which Core's handlers can't see), with the same trade-off: acceptable, since the user can ask for another (`POST /auth/resend-confirmation`). Work that must happen needs a transactional outbox: the full template's ADR 016 and its `Infrastructure/Outbox/` are the reference.

# Shopping Lists

The decisions specific to Cartly's own feature:

- **A small aggregate.** A `ShoppingList` holds its items and members, and every rule about them is a method on it ([ADR 019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}})). It refuses a broken rule with a domain exception ([ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}})).
- **Money is exact.** An item has an optional quantity and an optional unit price; its line total is the price times the quantity, rounded to the currency's minor units. The currency is chosen when the list is created and never changes ([ADR 037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}})).
- **Lists are edited together.** Each list has a version, sent as an `ETag`; a change may send `If-Match`, and a write that loses a race is a 409 the client resolves by reloading ([ADR 020]({{< relref "architecture-decisions/adr-020-optimistic-concurrency-xmin-etags" >}}), [ADR 024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}}), [ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}})).
- **Sharing is by invitation.** The owner invites by email or by link; the token is kept only as a hash, and someone who isn't on a list gets the same 404 as for a missing one ([ADR 021]({{< relref "architecture-decisions/adr-021-list-sharing-and-invitations" >}})).
- **Tables are paged, sorted and searched by the API,** ignoring case and accents ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}})).
- **Emails are Liquid templates sent through one `IEmailSender`,** rendered by Fluid with every HTML value encoded ([ADR 040]({{< relref "architecture-decisions/adr-040-liquid-email-templates-and-one-sender" >}})).

# The Frontend

Angular with standalone components, laid out in `core/`, `shared/` and one folder per feature (`auth`, `home`, `invitations`, `profile`, `shopping-lists`, `users`), which never import each other ([ADR 027]({{< relref "architecture-decisions/adr-027-frontend-structure" >}})). The UI is Spartan's components on Tailwind 4, styled only with the theme's tokens, so light and dark themes come for free ([ADR 025]({{< relref "architecture-decisions/adr-025-spartan-ui-and-theming" >}})); forms are Signal Forms ([ADR 026]({{< relref "architecture-decisions/adr-026-signal-forms" >}})); collections are TanStack tables whose state lives in the URL ([ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}})). Its types are generated from the API's committed OpenAPI document ([ADR 036]({{< relref "architecture-decisions/adr-036-public-api-reference-and-committed-contract" >}})).

It holds no credential: the session is an HttpOnly cookie the browser sends by itself, so a reload or a new tab stays signed in, and HttpClient echoes the antiforgery cookie as a header. The app and `/api` share one origin (the dev server's proxy locally, the gateway in production), so there's no CORS. See [The frontend]({{< relref "guides/frontend" >}}) and [the frontend stack]({{< relref "stack/frontend" >}}).

# Authentication

The API manages accounts with ASP.NET Core Identity (passwords, lockout, roles) and signs users in with Identity's own application cookie: HttpOnly, `SameSite=Strict`, always `Secure`, lasting 14 days (sliding, Identity's default), with no tokens in the browser. Signed-in requests other than GET also need an antiforgery token. Logout deletes the cookie. See [ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}}) and [ADR 013]({{< relref "architecture-decisions/adr-013-user-management-aspnetcore-identity" >}}). Scripts and apps that can't keep a cookie get a short-lived bearer token from `POST /auth/token` instead ([ADR 018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}})).

Roles and permissions are smart enums; the account's Identity roles grant the permissions, which Identity's claims factory writes into the session ([ADR 011]({{< relref "architecture-decisions/adr-011-role-based-permissions" >}})). Rules about one resource, such as "only the list's owner", live in the use cases. Email confirmation is required before sign-in; password reset and change come from Identity too, and a password change ends every other session within 30 minutes (the security stamp). Login, registration, the token and the account email endpoints are rate limited per client address, and invitations per user, on top of a global limiter ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})). There's no 2FA or external sign-in; Identity supports both, and Keycloak brings them in the full template.

# Orchestration

[.NET Aspire](https://aspire.dev) describes the whole system once, in `backend/src/Cartly.AppHost/AppHost.cs` ([ADR 002]({{< relref "architecture-decisions/adr-002-aspire-orchestration" >}})):

- **Locally,** `dotnet run --project src/Cartly.AppHost` starts Postgres, Redis and RabbitMQ (persistent containers with data volumes, and Redis Insight), the `migrations` resource (`dotnet ef database update`), Mailpit to catch emails, the API, and the Angular dev server, with service discovery and the Aspire dashboard for logs, traces and metrics. Every request is HTTPS, development included ([ADR 016]({{< relref "architecture-decisions/adr-016-https-in-development" >}})).
- **In production,** `aspire do push` builds and pushes the images, tagged with the commit, and `aspire publish` writes a Docker Compose file: the same services without Mailpit or the dev server, the Angular build in a static-site container, and a YARP gateway in front that routes `/api` to the API and sets the security headers, published on the server's loopback for the nginx the server shares with other sites, which terminates TLS. The server runs only Docker Compose and that nginx ([ADR 033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}}), [ADR 043]({{< relref "architecture-decisions/adr-043-shared-nginx-edge" >}}); [Deploying]({{< relref "guides/deploying" >}}), [The gateway]({{< relref "stack/gateway" >}})).

What differs between the two lives in `AppHost.cs` behind `builder.ExecutionContext.IsRunMode` and in its `Extensions/`; only secrets and the deployment's own values differ between environments.
