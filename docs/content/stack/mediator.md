---
title: "Mediator"
weight: 20
---

# Mediator

## Overview
[Mediator](https://github.com/martinothamar/Mediator), by Martin Othamar, sends a message (a command, a query or a notification) to its handler. A source generator writes the dispatch code at compile time, so there's no reflection when it runs.

Its interfaces look like MediatR's (`ICommand<T>`, `IQuery<T>`, `INotification`, `IPipelineBehavior<,>`), but it's a different library. Cartly doesn't use MediatR.

## Why Cartly uses it
Mediator keeps the HTTP layer apart from what the application does. An endpoint sends a command or query and gets a `Result` back; the use case knows nothing about HTTP.

A single pipeline also gives every use case the same cross-cutting behavior (logging, caching), and domain events go through the same dispatcher. Mediator was picked over MediatR for its source generation: no reflection-based registration and less runtime overhead, at the cost of a build-time generator step (`Mediator.SourceGenerator`, a private analyzer reference in `Cartly.Web.csproj`).

The decision is [ADR 003]({{< relref "architecture-decisions/adr-003-fastendpoints-mediator" >}}).

## Configuration
`backend/src/Cartly.Web/Configurations/MediatorConfigurations.cs` registers it. Handlers are scoped, because they use the scoped `DbContext`. The generator scans the four assemblies that have handlers: Core (domain event handlers), UseCases, Infrastructure and Web.

`backend/src/Cartly.Web/Configurations/MediatorConfigurations.cs`:
```csharp
options.ServiceLifetime = ServiceLifetime.Scoped;
// ...
options.PipelineBehaviors = [typeof(LoggingBehavior<,>), typeof(CachingBehavior<,>)];
```

## Usage in Cartly
**Commands and queries** are records in UseCases, one folder per use case, each next to its handler. A command changes state; a query only reads (CQS). Both return a `Result<T>` or `Result` (C# unions, ADR 040), so expected failures (not found, forbidden, invalid) are `Error` values, not exceptions.

`backend/src/Cartly.UseCases/ShoppingListItems/Add/AddShoppingListItemCommand.cs`:
```csharp
public record AddShoppingListItemCommand(
    ShoppingListId ListId,
    ShoppingListItemId? ItemId,
    // ...
) : ICommand<Result<ShoppingListDto>>;
```

**A handler** has one `Handle` method. It loads the aggregate through `IRepository<T>`, decides whether the caller may act, calls the aggregate's methods and saves.

`backend/src/Cartly.UseCases/ShoppingListItems/Add/AddShoppingListItemHandler.cs`:
```csharp
public class AddShoppingListItemHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<AddShoppingListItemCommand, Result<ShoppingListDto>>
```

**Pipeline behaviors** wrap every message, in the order they're registered. `LoggingBehavior` comes first, so it also times cache hits. It logs the message's type name only, never its contents. `CachingBehavior` comes second: it answers queries that implement `ICacheable` from [HybridCache]({{< relref "stack/hybridcache-and-redis" >}}), and passes everything else through.

`backend/src/Cartly.Web/Behaviors/LoggingBehavior.cs`:
```csharp
LogMessages.HandlingRequest(_logger, typeof(TRequest).Name);

var sw = Stopwatch.StartNew();

var response = await next(request, cancellationToken);
```

**Domain events** are notifications. An entity registers them (`RegisterDomainEvent`), and once `SaveChanges` succeeds, `EventDispatchInterceptor` hands them to `MediatorDomainEventDispatcher`, which publishes each one through Mediator. Their handlers live in Core, next to their aggregate.

`backend/src/Cartly.Core/Aggregates/InvitationAggregate/Handlers/InvitationCreatedEventHandler.cs`:
```csharp
public class InvitationCreatedEventHandler(
    IRepository<User> users,
    IRepository<ShoppingList> shoppingLists,
    IEmailSender emailSender
) : INotificationHandler<InvitationCreatedEvent>
```

## Project conventions
- **One folder per use case:** `UseCases/<Feature>/<Verb>/`, holding `<Verb><Noun>Command.cs` or `<Verb><Noun>Query.cs` and `<Verb><Noun>Handler.cs`. The architecture tests check the `Command`/`Query` suffixes, that the type starts with its folder's name and that handlers live only in UseCases.
- **Handlers depend on ports,** never on infrastructure: `IRepository<T>`, query-service interfaces, `ICurrentUser`, `IIdentityService`, `TimeProvider`. They use their primary-constructor parameters directly.
- **Return an `Error` for expected outcomes** (`return ShoppingListErrors.NotFound;`, from the use case's `<Aggregate>Errors`), and throw only for the unexpected. The descriptions reach the caller.
- **Domain event handlers live in Core** (`Core/Aggregates/<Aggregate>/Handlers/`) and use only Core (`ConventionTests.DomainEventHandlers_LiveInCore`). Work that needs a UseCases port, such as sending an account email, belongs in the use case itself.
- **A new cross-cutting concern is a pipeline behavior** in `Web/Behaviors/`, registered in `MediatorConfigurations`, where its place in the order matters.

## Gotchas and limitations
- **Domain events are best-effort.** They're published after the save has committed, in the same process. A failing handler is logged and never fails the request, and nothing retries it. An event a use case publishes itself after saving (`IMediator.Publish`) isn't wrapped that way: a failing handler fails that request, after the save. Work that must reliably follow a change needs a transactional outbox, which Cartly leaves out (see [Design decisions]({{< relref "architecture/design-decisions" >}}), Transactions and side effects).
- **A use case can publish an event itself,** after saving, when the event needs an id that only exists once the row is added. Then a failing handler does fail the request.
- **Behaviors see every message,** commands included. Keep them cheap, and never log a message's contents: commands carry passwords and invitation tokens.

> [!WARNING]
> **A cache hit skips the handler.** `CachingBehavior` returns a cached result without calling the handler, so any authorization the handler does is skipped too. Only queries whose handler does no per-caller authorization may implement `ICacheable`. [HybridCache and Redis]({{< relref "stack/hybridcache-and-redis#caching-and-authorization" >}}) explains which ones are safe.

## Further reading
- [Mediator on GitHub](https://github.com/martinothamar/Mediator): the README covers the generator's options, lifetimes and pipeline behaviors.
- [CQS](https://martinfowler.com/bliki/CommandQuerySeparation.html), Martin Fowler.
- [Domain events: design and implementation](https://learn.microsoft.com/en-us/dotnet/architecture/microservices/microservice-ddd-cqrs-patterns/domain-events-design-implementation), Microsoft Learn.
