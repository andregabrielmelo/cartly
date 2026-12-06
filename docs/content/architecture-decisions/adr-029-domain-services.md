---
title: "ADR 029: Domain services, only when no single object owns the rule"
weight: 290
---

# ADR 029: Domain services, only when no single object owns the rule

## Status
Accepted.

## Context
Cartly's domain logic lives in its aggregates (`ShoppingList.AddItem`, `ShoppingList.AddMember`) and value objects (`Money.Add`, `Quantity.Create`). The orchestration of a request lives in UseCases handlers. Cartly has no domain service, and nothing said when one would be right or what it may depend on.

Two readings of "domain service" pull in different directions:
- **Evans's** (*Domain-Driven Design*, ch. 5): a stateless operation that's a meaningful concept in the domain but doesn't belong naturally to any entity or value object, often because it involves several of them. It's named in the ubiquitous language, and its interface is defined in terms of other domain objects.
- **ardalis/CleanArchitecture's `DeleteContributorService`:** a class in Core that loads an aggregate through the repository, deletes it, and publishes a domain event. That's useful, but it's orchestration (load, act, save, notify), which Cartly keeps in its UseCases handlers.

Without a rule, two failure modes are likely:
- the anemic model, where behavior drifts out of aggregates into "services", and entities turn into bags of properties;
- a second application layer in Core, with services that load, save and send, duplicating what handlers do and pulling infrastructure concerns inward.

Alternatives considered:
- **Forbid domain services.** It's simple, but it forces a real multi-object rule into one aggregate that doesn't own it, or into a handler, where it's mixed with orchestration and harder to test.
- **Follow ardalis's broader shape.** It would split orchestration between Core and UseCases with no clear line between them.

## Decision
Behavior goes in the first place that fits:
1. **The aggregate root,** or an entity inside it, when the behavior is about that one object.
2. **A value object,** when it's about that value's own data.
3. **A domain service,** only for a genuine domain operation, a business rule or calculation, that involves several domain objects and belongs naturally to none of them.

Complex logic isn't a reason for a domain service, and neither is making an entity smaller.

When one is warranted:
- **Place and name:** `Core/Services/<Name>.cs`, named for the operation in the domain's language (a policy or a calculation), not `<Aggregate>Service` or `<Aggregate>Manager`.
- **Shape:** stateless. Domain objects come in as arguments, and a value or a `Result` comes out. It changes the aggregates it's given only through their public methods.
- **Dependencies:** preferably none, which makes it a `static` class or one created with `new`. It may take a Core or SharedKernel abstraction (`IRepository<T>`, a port in `Core/Interfaces`) when the operation genuinely needs data beyond its arguments. Never `DbContext`, HTTP, email, Identity or anything from Infrastructure; `LayerDependencyTests` already forbids those in Core.
- **No interface by default.** It gets one only for a real second implementation or a dependency that must be inverted. A pure service is tested directly, so substitution isn't a reason.
- **With dependencies:** they're kept in `private readonly` fields (`ConventionTests`), and the service is registered as scoped in Infrastructure's DI.

What stays out:
- **Orchestration stays in the UseCases handler:** loading aggregates, authorization, saving, cache invalidation, emails. That holds even when several handlers share a step; a shared step is a specification, a domain method or a private helper.
- **Not every class in Core is a domain service.** Domain event handlers (`Handlers/`), specifications and errors have their own rules.

## Consequences
- **Aggregates stay behavior-rich.** The first two steps keep most rules where their data is, and a domain service needs a reason that names the objects involved.
- **Pure domain services are trivial to test.** Without dependencies, they're unit tested with real domain objects and no doubles.
- **There is one place for orchestration** (UseCases) and one for rules (Core). A Core class that loads or saves is a smell to fix, not a pattern to copy.
- **A judgment call remains:** whether a rule "belongs naturally to none" of its objects. When in doubt, put it in the aggregate that enforces the invariant, and move it to a service only when a second aggregate's data is truly part of the rule.
- **Cartly's samples differ from ardalis's.** Code copied from ardalis/CleanArchitecture's `Core/Services` is reshaped into a handler.

The rule is summarized in AGENTS.md §5 and spelled out in `.claude/rules/domain-model.md`.
