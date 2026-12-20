---
title: "ADR 044: DomainException comes from the shared kernel"
weight: 440
---

# ADR 044: DomainException comes from the shared kernel

## Status
Accepted. Decided on 2026-12-15. Amends [ADR 041]({{< relref "architecture-decisions/adr-041-a-small-shared-kernel-package" >}}) (`DomainException` moves from Core to the `Redakas.SharedKernel` package).

## Context
ADR 041 kept `DomainException`, the base of the exceptions an aggregate throws when a business rule refuses an action ([ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}})), in Core as one of Cartly's own choices. The class itself says nothing about Cartly: it's an abstract exception with a message. What is Cartly's is which rules exist, their messages, and how Web answers them.

Alternatives considered:
- **Leave it in Core.** Nothing to release, but another project that refuses rules the same way copies the class.
- **Move the middleware too.** It maps Cartly's own exceptions to statuses through Cartly's results, and would bring ASP.NET Core into the kernel.

## Decision
**`DomainException` comes from `Redakas.SharedKernel` 2.2.0 (namespace `Redakas.SharedKernel`), and `Cartly.Core.Exceptions` goes.**
- **The rules' exceptions stay in Core,** one sealed class per rule in `Aggregates/<Aggregate>/Exceptions/`, each with its message for the user.
- **`DomainExceptionMiddleware` stays in Web,** and answers them as before: 409, or 404 for the not-found exceptions it lists.
- **The timestamp and optimistic-lock markers stay in Core** ([ADR 041]({{< relref "architecture-decisions/adr-041-a-small-shared-kernel-package" >}})).

## Consequences
- Every project on the kernel can refuse a rule the same way, without a copy of the base class.
- Nothing changes for the API's clients.
- The kernel's own rule asks for more than one project that uses a type, and today only Cartly uses this one. It's accepted because the class is tiny and adds no dependency.
- A change to the base class is now a release of the package.
- 2.2.0 also raises the kernel's lowest `Ardalis.Specification` to 10.0.0, the version Cartly already uses.
