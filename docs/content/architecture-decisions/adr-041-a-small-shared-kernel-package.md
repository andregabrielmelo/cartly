---
title: "ADR 041: A small shared kernel as a package"
weight: 410
---

# ADR 041: A small shared kernel as a package

## Status
Accepted. Amends [ADR 001]({{< relref "architecture-decisions/adr-001-clean-architecture-layering" >}}) (the base types and domain event dispatch come from a package, Cartly's own move into Core, and there is no `Cartly.SharedKernel` project) and [ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}) (the results come from a package). Amended by [ADR 044]({{< relref "architecture-decisions/adr-044-domain-exception-from-the-shared-kernel" >}}) (`DomainException` comes from the package too). Amended by [ADR 045]({{< relref "architecture-decisions/adr-045-value-objects-throw" >}}) (UseCases references `Redakas.Results`, and Core doesn't).

## Context
`Cartly.SharedKernel` held two kinds of types:
- **Types any project with an aggregate needs:** `EntityBase` (with its `int`, `TId` and `TId`-plus-`TKey` variants), `ValueObject`, `IAggregateRoot`, `IHasTimestamps`, `IHasOptimisticLock`, `IDomainEvent` (a Mediator `INotification`), `DomainEventBase`, `IHasDomainEvents`, `HasDomainEventsBase`, the `IDomainEventDispatcher` port, Mediator's dispatcher and its handler interface, and the repositories on `Ardalis.Specification`.
- **Types that are Cartly's choices:** the persistence exceptions Cartly's use cases react to, `DomainException`, `Optional<T>` and the results ([ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}})).

The first kind was copied into each new project, and a fix in one copy never reached the others. An earlier package, `Redakas.SharedKernel` 1.0.0, tried to share everything and so carried Cartly's choices with it: the persistence exceptions and `Ardalis.GuardClauses` came along whether a project wanted them or not.

Alternatives considered:
- **Keep copying.** Free today, and the copies drift.
- **Share the whole of `Cartly.SharedKernel`.** Every project would take Cartly's exceptions, its results and its `Optional<T>`, which is what made 1.0.0 hard to use elsewhere.
- **Keep `Cartly.SharedKernel` for Cartly's own types.** A project of its own for a handful of small files, and every project that uses them references Core anyway.
- **A package with no dependencies at all**, leaving Mediator's dispatcher to each project. Every project that uses the kernel publishes its events through Mediator, so each would repeat the dispatcher and declare `INotification` on every event.
- **A git submodule or a source package.** Shares the code without versions a project can pin and update one at a time.

## Decision
**The base types, Mediator's domain event dispatch, the repositories and `Optional<T>` come from `Redakas.SharedKernel` 2.1.0, and the results from `Redakas.Results` 1.0.0, NuGet packages that Core references; the little that's left moves into Core, the persistence exceptions go, and `Cartly.SharedKernel` is removed.**
- **The package** ([its repository](https://github.com/andregabrielmelo/Redakas.SharedKernel), namespace `Redakas.SharedKernel`, `net10.0` and `net11.0`) holds the first kind of types above, all but `IHasTimestamps` and `IHasOptimisticLock`, plus `Optional<T>`, which any API with PATCH-like changes needs. It depends on `Mediator.Abstractions`, `Ardalis.Specification` and the logging abstractions (part of the framework on `net11.0`), no longer on `Ardalis.GuardClauses`: `ValueObject` guards with `ArgumentNullException.ThrowIfNull`. `LayerDependencyTests.RedakasSharedKernel_DependsOnlyOnItsDeclaredPackages` fails if it ever references anything else, Cartly included.
- **The timestamp and optimistic-lock markers are Cartly's own, in `Core/Interfaces/`.** The shared ones are in `Redakas.EntityFrameworkCore`, next to the interceptors that give them meaning, and Core can't reference an EF Core package ([ADR 001]({{< relref "architecture-decisions/adr-001-clean-architecture-layering" >}})). Cartly keeps its own copies, which Infrastructure's own interceptors read.
- **The results come from `Redakas.Results`** ([its repository](https://github.com/andregabrielmelo/Redakas.Results), namespace `Redakas.Results`, `net11.0` for C# 15 unions): the same `Result<T>`, `Result`, `Error`, `ErrorType` and `Success` as [ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}) describes, with no dependencies (`LayerDependencyTests.RedakasResults_DependsOnlyOnTheBcl`).
- **Core holds the rest of what `Cartly.SharedKernel` held,** each in the folder and namespace of its kind: `IHasTimestamps` and `IHasOptimisticLock` in `Interfaces/` (`Cartly.Core.Interfaces`) and `DomainException` in `Exceptions/` (`Cartly.Core.Exceptions`). Core references both packages, `Ardalis.Specification` and `Mediator.Abstractions` itself, and the projects above get them through it. Each project imports what it uses through its global usings.
- **The persistence exceptions go.** `UniqueConstraintViolationException` was thrown but caught nowhere, and `ConcurrencyConflictException` only wrapped EF Core's `DbUpdateConcurrencyException`, so the repository no longer translates save failures, and `ConcurrencyConflictMiddleware` (Web, which may reference EF Core) answers EF's exception with the same 409. A use case can no longer tell a lost race apart, so a revoke that loses to someone using the invitation gets the generic concurrency 409, not a message of its own.
- **Events stay as they were:** `IDomainEvent` is an `INotification`, so an event is `: DomainEventBase` and the package's `MediatorDomainEventDispatcher`, registered by Infrastructure, publishes it.
- **Updates arrive like any other package:** Dependabot's `redakas` group (`Redakas.*`) proposes them, and the lock files pin the exact build.
- **The other Redakas packages are not adopted.** `Redakas.ValueObjects`, `Redakas.Mediator` and `Redakas.EntityFrameworkCore`, each in its own repository, were seeded from Cartly's code but stay out of it until a decision of their own takes one.

## Consequences
- **A fix to a base type or the results is made once,** in its package's repository, and reaches Cartly through a version bump.
- **A change to a base type is a release,** not an edit: Cartly can't change `EntityBase` in a pull request of its own, and a breaking change needs a new major version of the package.
- **Two markers are copied, not shared.** A fix to `Redakas.EntityFrameworkCore`'s `IHasTimestamps` or `IHasOptimisticLock` doesn't reach Cartly's; they're one property or two each.
- **The kernel brings Mediator and Specification to every project that uses it.** A project that only wants `ValueObject` gets them too; every project Cartly's kernel serves uses both.
- **Restore needs the package source,** nuget.org, as it does for every other package, and the lock files change with each new version.
- **ADR 001 loses a layer.** Core is the innermost project, with the packages below it, and references nothing in the solution; `ProjectReferenceTests` and `LayerDependencyTests` check four layers. Code that only needs `DomainException` or a marker gets the domain with it, but every project that needs one already references Core.
- **A lost race has one answer.** With no exception of Cartly's own, a use case can't catch a lost race to answer it its own way; every one is the generic 409.
- **The packages know nothing of Cartly,** and nothing in Cartly depends on a shared kernel project of its own.
