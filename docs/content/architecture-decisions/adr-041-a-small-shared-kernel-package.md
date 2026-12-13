---
title: "ADR 041: A small shared kernel as a package"
weight: 410
---

# ADR 041: A small shared kernel as a package

## Status
Accepted. Amends [ADR 001]({{< relref "architecture-decisions/adr-001-clean-architecture-layering" >}}) (the base types and domain event dispatch come from a package, and `Cartly.SharedKernel` keeps the rest).

## Context
`Cartly.SharedKernel` held two kinds of types:
- **Types any project with an aggregate needs:** `EntityBase` (with its `int`, `TId` and `TId`-plus-`TKey` variants), `ValueObject`, `IAggregateRoot`, `IHasTimestamps`, `IHasOptimisticLock`, `IDomainEvent` (a Mediator `INotification`), `DomainEventBase`, `IHasDomainEvents`, `HasDomainEventsBase`, the `IDomainEventDispatcher` port, Mediator's dispatcher and its handler interface, and the repositories on `Ardalis.Specification`.
- **Types that are Cartly's choices:** the persistence exceptions Cartly's use cases react to, `DomainException`, `Optional<T>` and the results ([ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}})).

The first kind was copied into each new project, and a fix in one copy never reached the others. An earlier package, `Redakas.SharedKernel` 1.0.0, tried to share everything and so carried Cartly's choices with it: the persistence exceptions and `Ardalis.GuardClauses` came along whether a project wanted them or not.

Alternatives considered:
- **Keep copying.** Free today, and the copies drift.
- **Share the whole of `Cartly.SharedKernel`.** Every project would take Cartly's exceptions, its results and its `Optional<T>`, which is what made 1.0.0 hard to use elsewhere.
- **A package with no dependencies at all**, leaving Mediator's dispatcher to each project. Every project that uses the kernel publishes its events through Mediator, so each would repeat the dispatcher and declare `INotification` on every event.
- **A git submodule or a source package.** Shares the code without versions a project can pin and update one at a time.

## Decision
**The base types, Mediator's domain event dispatch and the repositories come from `Redakas.SharedKernel` 2.0.0, a NuGet package, and `Cartly.SharedKernel` references it and keeps what's Cartly's own.**
- **The package** ([its repository](https://github.com/andregabrielmelo/Redakas.SharedKernel), namespace `Redakas.SharedKernel`, `net10.0` and `net11.0`) holds the first kind of types above, all but `IHasTimestamps` and `IHasOptimisticLock`. It depends on `Mediator.Abstractions`, `Ardalis.Specification` and the logging abstractions (part of the framework on `net11.0`), no longer on `Ardalis.GuardClauses`: `ValueObject` guards with `ArgumentNullException.ThrowIfNull`. `LayerDependencyTests.RedakasSharedKernel_DependsOnlyOnItsDeclaredPackages` fails if it ever references anything else, Cartly included.
- **The timestamp and optimistic-lock markers stay in `Cartly.SharedKernel`.** The shared ones are in `Redakas.EntityFrameworkCore`, next to the interceptors that give them meaning, and Core can't reference an EF Core package ([ADR 001]({{< relref "architecture-decisions/adr-001-clean-architecture-layering" >}})). Cartly keeps its own copies, and Infrastructure's own interceptors keep them.
- **`Cartly.SharedKernel` keeps** `IHasTimestamps`, `IHasOptimisticLock`, the persistence exceptions, `DomainException`, `Optional<T>` and `Results/`. Its packages (`Ardalis.Specification`, `Ardalis.GuardClauses`, `Mediator.Abstractions`) stay as they were. Core, UseCases, Infrastructure and their tests import both namespaces through their global usings.
- **Events stay as they were:** `IDomainEvent` is an `INotification`, so an event is `: DomainEventBase` and the package's `MediatorDomainEventDispatcher`, registered by Infrastructure, publishes it.
- **Updates arrive like any other package:** Dependabot's `redakas` group (`Redakas.*`) proposes them, and the lock files pin the exact build.
- **The other Redakas packages are not adopted.** `Redakas.Results`, `Redakas.ValueObjects`, `Redakas.Mediator` and `Redakas.EntityFrameworkCore`, each in its own repository, were seeded from Cartly's code but stay out of it until a decision of their own takes one.

## Consequences
- **A fix to a base type is made once,** in the package's repository, and reaches Cartly through a version bump.
- **A change to a base type is a release,** not an edit: Cartly can't change `EntityBase` in a pull request of its own, and a breaking change needs a new major version of the package.
- **Two markers are copied, not shared.** A fix to `Redakas.EntityFrameworkCore`'s `IHasTimestamps` or `IHasOptimisticLock` doesn't reach Cartly's; they're one property or two each.
- **The kernel brings Mediator and Specification to every project that uses it.** A project that only wants `ValueObject` gets them too; every project Cartly's kernel serves uses both.
- **Restore needs the package source,** nuget.org, as it does for every other package, and the lock files change with each new version.
- **ADR 001's layers are unchanged.** The package sits below `Cartly.SharedKernel` and knows nothing of Cartly.
