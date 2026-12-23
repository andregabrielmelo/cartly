---
title: "Patterns"
weight: 30
aliases:
  - "/patterns/"
---

# Patterns

The design patterns Cartly uses, where each one lives, and where to read more. Modeled on [NimblePros/eShopOnWeb's pattern list](https://github.com/NimblePros/eShopOnWeb/blob/main/docs/explore/patterns.md); the *why* behind each choice is in the [design decisions]({{< relref "architecture/design-decisions" >}}) and the ADRs. Paths are under `backend/src/Cartly.*`.

## Clean Architecture

Dependencies point inward: Core ← UseCases ← Infrastructure ← Web. The domain and the use cases know nothing about EF Core, ASP.NET Core or email; the architecture tests (`LayerDependencyTests`, `ProjectReferenceTests`) fail the build when that slips. [ADR 001]({{< relref "architecture-decisions/adr-001-clean-architecture-layering" >}}), [ardalis/CleanArchitecture](https://github.com/ardalis/CleanArchitecture).

## REPR endpoints

One class per endpoint, with its own Request, the Endpoint and its Response together in the endpoint's folder (and its own validator, one type per file), instead of controllers with many actions: `Web/Endpoints/<Feature>/<Endpoint>/`, on [FastEndpoints](https://fast-endpoints.com/). [ADR 003]({{< relref "architecture-decisions/adr-003-fastendpoints-mediator" >}}), [ADR 023]({{< relref "architecture-decisions/adr-023-a-folder-per-endpoint" >}}), [DevIQ: REPR](https://deviq.com/design-patterns/repr-design-pattern).

## Mediator, commands and queries

Endpoints send a command or a query (one folder per use case, `UseCases/<Aggregate>/<VerbNoun>/`, such as `ShoppingLists/AddShoppingListItem/`) through [Mediator](https://github.com/martinothamar/Mediator) (source-generated, not MediatR), and one handler answers it. Cross-cutting steps are **pipeline behaviors** around every handler: `LoggingBehavior` and `CachingBehavior` (`Web/Behaviors`). [DevIQ: Mediator](https://deviq.com/design-patterns/mediator-pattern).

## Repository and Specification

Use cases load and save aggregates through a generic `IRepository<T>` (Redakas.SharedKernel's, implemented by `Infrastructure/Data/EntityFrameworkRepository`). A lookup is a specification class in the aggregate's `Specifications/` folder (`ShoppingListByIdSpecification`, `UsersByIdsSpecification`), not a new repository method. Lists read with `FromSqlRaw` through **query services** instead (`ListShoppingListsQueryService`, `ListUsersQueryService`), straight into DTOs. [DevIQ: Repository](https://deviq.com/design-patterns/repository-pattern), [Specification](https://deviq.com/design-patterns/specification-pattern), [Ardalis.Specification](https://github.com/ardalis/Specification).

## Result

Use cases return `Result` / `Result<T>`, C# 15 unions of a value (or `Success`) and an `Error`, instead of throwing for expected outcomes. An `Error` has a description for people and a type (`NotFound`, `Invalid`, `Forbidden`, `Conflict`, …). The ready-made ones live on `<Aggregate>Errors` (`ShoppingListErrors.NotFound`), and value objects' `Create` returns an `Invalid` error, which the use case passes on. Endpoints turn them into HTTP responses only through `Web/Extensions/ResultExtensions.cs`, as RFC 9457 problem details. [ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}}), [ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}), [Milan Jovanović: C# union types vs the result pattern](https://milanjovanovic.tech/blog/csharp-union-types-vs-result-pattern).

## Guard clauses

Methods reject impossible input at their first line, with [Ardalis.GuardClauses](https://github.com/ardalis/GuardClauses) (`Guard.Against.Null`, `Guard.Against.NullOrEmpty`, ...), as `User` and `Money` do. Guards are for bugs only, never for user input. For a rule checked in several places, add your own `IGuardClause` extension, as eShopOnWeb's `GuardExtensions` does. [DevIQ: Guard clause](https://deviq.com/design-patterns/guard-clause).

## Entities, aggregates and value objects

`ShoppingList` and `User` are aggregate roots (`IAggregateRoot`, `EntityBase<TSelf, TId>`): only the root changes its state and its children's (`ShoppingListItem`, `ShoppingListMember`), through `void` methods that enforce its rules, and other aggregates are referenced by id. Ids and simple primitives are [Vogen](https://github.com/SteveDunn/Vogen) value objects that validate on construction (`ShoppingListId`, `ShoppingListName`, `UserName`); compound ones derive from `ValueObject` (Redakas.SharedKernel's) and are immutable (`Money`, `Quantity` and `EmailAddress` in `Core/ValueObjects`). `Money` follows Fowler's: an amount always exact to its currency's minor units, which refuses to add another currency. Ids of new aggregates are UUIDv7s the app makes (`ShoppingListId.New()`), so an entity is complete before it's saved and a client can make an item's id, which makes a repeated add harmless. [ADR 005]({{< relref "architecture-decisions/adr-005-vogen-strongly-typed-ids" >}}), [ADR 037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}), [DevIQ: Aggregate](https://deviq.com/domain-driven-design/aggregate-pattern), [Value object](https://deviq.com/domain-driven-design/value-object), [Fowler: Money](https://martinfowler.com/eaaCatalog/money.html).

## Domain exceptions

An aggregate method that refuses an action throws a sealed exception for that rule, from its `Exceptions/` folder (`TooManyItemsException`, `OwnerCannotLeaveException`), with the user's message in `DefaultMessage`. Handlers don't catch it; `Web/Middleware/DomainExceptionMiddleware` answers it. Everything else a user can cause stays a `Result`, and only a bug reaches a guard. [ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}}), [Results and exceptions]({{< relref "stack/domain-toolkit" >}}).

## Optional changes

A partial change, such as `PATCH …/items/{itemId}`, carries each field as an `Optional<T>` (Redakas.SharedKernel's): `default` means "not given", and a given `null` clears the field. `ShoppingListItemChanges` holds one per field, and `ShoppingList.UpdateItem` applies only what was given.

## Save interceptors

What must happen on every save, whatever the use case, is an EF Core `SaveChangesInterceptor` in `Infrastructure/Data/Interceptors/`, and an entity opts in with a marker interface from `Core/Interfaces`:
- `TimestampInterceptor` sets `CreatedAtUtc`/`UpdatedAtUtc` of `IHasTimestamps` entities from the injected `TimeProvider`, and the root's `UpdatedAtUtc` when only a child changed.
- `OptimisticLockInterceptor` raises the `Version` of `IHasOptimisticLock` aggregates by one per save that changes them, children included.
- `EventDispatchInterceptor` publishes the domain events after the save.

The domain never sets these, so no use case can forget them.

## Optimistic concurrency

A list's `Version` is a concurrency token: EF adds it to the `UPDATE`'s `WHERE`, so a save that lost a race changes nothing and throws EF Core's `DbUpdateConcurrencyException`, which `ConcurrencyConflictMiddleware` answers with 409. The API sends the version as a strong `ETag`; a change may send it back in `If-Match`, and the handler answers 412 when it's stale (`ConcurrencyErrors`). Nothing retries: the client reloads. [ADR 020]({{< relref "architecture-decisions/adr-020-optimistic-concurrency-xmin-etags" >}}), [ADR 024]({{< relref "architecture-decisions/adr-024-application-managed-aggregate-versions" >}}), [ADR 038]({{< relref "architecture-decisions/adr-038-one-save-per-write" >}}), [Fowler: Optimistic Offline Lock](https://martinfowler.com/eaaCatalog/optimisticOfflineLock.html).

## Sort and search as data

A table's order is a `SortOrder<TField>` (`UseCases/Sorting`), whose field is an enum of what that list may be sorted by (`ShoppingListSortField`). The endpoint parses `sort=-updated` with `SortParameter`, and the entity's `ApplyOrdering` extension (`ShoppingListQueryExtensions`) maps each field to a LINQ `OrderBy` ending with the id, so no request value ever reaches the SQL. A search is a parameter to `unaccent(...) ILIKE`, escaped by `SearchPatterns.Literal`. [ADR 030]({{< relref "architecture-decisions/adr-030-server-side-table-operations" >}}).

## Smart enums

Closed sets with behavior are [Ardalis.SmartEnum](https://github.com/ardalis/SmartEnum)s, not plain enums or string constants: `Currency` and `MeasurementUnit` (`Core/Enumerations`, stored by name; a currency knows its minor units and rounds), `Permission` and `Role` (`UseCases/Authorization`; `Role.PermissionsFor`), and `CacheProfile`. [ADR 019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}}), [ADR 011]({{< relref "architecture-decisions/adr-011-role-based-permissions" >}}).

## Domain events

An aggregate records what happened (`RegisterDomainEvent`), and handlers react after `SaveChanges` succeeds (`Infrastructure/Data/Interceptors/EventDispatchInterceptor`, Redakas.SharedKernel's `MediatorDomainEventDispatcher`). Handlers live in Core next to their aggregate (`InvitationCreatedEventHandler`, which emails an invitation) and use only Core ports; a reaction that needs a UseCases port (an account email through `IIdentityService`) is done by the use case itself, as `RegisterUserHandler` does. Best-effort and in-process: see [Transactions and side effects]({{< relref "architecture/design-decisions#transactions-and-side-effects" >}}). [DevIQ: Domain events](https://deviq.com/design-patterns/domain-events-pattern).

## Domain services

Behavior goes in the aggregate first, then in a value object. A domain service (`Core/Services/`) is only for a genuine domain operation over several domain objects that belongs to none of them. It's stateless, has no interface unless one is needed, and depends on nothing outside Core. Cartly has none yet. Orchestration (loading, saving, authorization, email) stays in the UseCases handler, unlike ardalis/CleanArchitecture's `DeleteContributorService`. [ADR 029]({{< relref "architecture-decisions/adr-029-domain-services" >}}).

## Ports and adapters

Core and UseCases declare what they need from the outside world as interfaces (**ports**), and Infrastructure implements them (**adapters**):

- `Core/Interfaces/IEmailSender` → `Infrastructure/Email/EmailSender`, which finds the email's template, renders its Liquid files and builds the message
- `Core/Interfaces/IEmailSender` → `QueuedEmailSender`: puts emails in RabbitMQ, for `SmtpEmailSender` to send, which tests replace with a fake that still renders the templates
- `UseCases/Interfaces/IIdentityService` → `Infrastructure/Identity/IdentityService`, over ASP.NET Core Identity ([ADR 013]({{< relref "architecture-decisions/adr-013-user-management-aspnetcore-identity" >}}))
- `UseCases/Interfaces/ITokenClaimsService` → `Infrastructure/Identity/IdentityTokenClaimService`, eShopOnWeb's token service ([ADR 018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}}))

Tests substitute the ports; [DevIQ: Adapter](https://deviq.com/design-patterns/adapter-design-pattern).

## Options, validated at startup

Every setting is a typed options class bound from configuration and validated before the app serves a request (`ValidateOnStart`), so a missing or wrong value stops startup with the setting's name: `Web/Configurations/OptionConfigurations`. A rule too big for a lambda gets an `IValidateOptions<T>` class (`JwtSettingsValidator`, after eShopOnWeb's). [Best practices: Options]({{< relref "architecture/best-practices#options" >}}).

## Middleware for cross-cutting request concerns

What applies to every request, regardless of endpoint, is ASP.NET Core middleware in `MiddlewareConfigurations`: forwarded headers, rate limiting, the session's antiforgery check, `UserContextEnrichmentMiddleware`, which tags each signed-in request's trace and logs with the user's id (after eShopOnWeb's), and the two that turn exceptions into problem details: `ConcurrencyConflictMiddleware` (a lost race, 409) and `DomainExceptionMiddleware` (a rule an aggregate refused, 409, or 404 for the not-found ones). The order is in [the project map]({{< relref "guides/project-map" >}}).

## Testing patterns

One test class per member or behavior (`<Type><Member>`), real Postgres through Testcontainers rather than an in-memory fake, functional tests over the real HTTP pipeline, architecture tests for the layer rules, and browser tests only for critical journeys. [ADR 006]({{< relref "architecture-decisions/adr-006-testing-strategy" >}}) has the details and a table of which layer tests what.
