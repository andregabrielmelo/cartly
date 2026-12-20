---
title: "Architecture"
weight: 40
---

# Architecture

How Cartly is put together and why, at the level of the whole codebase. The [Guides]({{< relref "guides" >}}) show how to build something; these pages explain the shape you're building into.

- **[Goals and design decisions]({{< relref "architecture/design-decisions" >}})**: the layers and what belongs in each, where validation happens, when to add an abstraction, and side effects after a save.
- **[Design principles]({{< relref "architecture/principles" >}})**: KISS, YAGNI, DRY, SOLID and CQS with Cartly's own examples, and what wins when they collide.
- **[Patterns]({{< relref "architecture/patterns" >}})**: the design patterns the code uses and where each one lives.
- **[Best practices]({{< relref "architecture/best-practices" >}})**: conventions for C#, settings, logging, rate limiting, health checks and the database.

The individual decisions, with their alternatives and trade-offs, are the [Architecture Decisions]({{< relref "architecture-decisions" >}}).
