---
title: "Design principles"
weight: 20
aliases:
  - "/principles/"
---

# Design principles

The rules are in [`AGENTS.md`](https://github.com/andregabrielmelo/cartly/blob/main/AGENTS.md) (Design principles). This page explains them with Cartly's own examples.

| Principle | What it means here | Cartly example |
|---|---|---|
| **KISS** | The simplest design that meets today's need. | A write that loses a race is answered 409 and the client reloads, rather than a retry loop or Polly (ADRs 024 and 038). |
| **YAGNI** | Nothing built for a predicted need. | One email sender for every email (`IEmailSender`), and per email a record, a small template class and its Liquid files, with no provider-hosted templates (ADR 040). Invitation tokens are made inline in the handler with the BCL, with no generator port: there's nothing to swap. The shopping list itself was cut to its essentials, and the extras wait in the backlog. |
| **DRY** | One home per piece of knowledge, not per look-alike line. | Each refusal's message lives once, in its exception's `DefaultMessage` (`TooManyItemsException`). Request validators stay separate per endpoint even when they look alike (ADR 023), because they change for different reasons. |
| **SOLID** | Clean Architecture's boundaries. | Ports (`IEmailSender`, `IIdentityService`) only for external resources, defined by the layer that needs them and implemented by Infrastructure (DIP); no endpoint base classes. |
| **CQS** | Commands change state, queries answer. | Aggregate actions return `void`, never `this` (`User.UpdateName`). |
| **Fail fast** | Programming errors throw at once; what a user can cause is a result, or a domain exception when an aggregate refuses it. | `Money.Add` throws on mixed currencies, which only a bug can cause, and so does `Money.Create` for an invalid amount, which is why handlers check user input with `Money.TryCreate` (ADR 045); a 501st item is a `TooManyItemsException` the API answers with 409 (ADR 032); a missing list is `ShoppingListErrors.NotFound`. |
| **Invariants where they live** | The domain checks its own rules even when a validator repeats them. | `Money` refuses 3 decimals although the request validator already does; the handler checks with `Money.TryCreate` and returns an `Error`. |

## When principles collide

1. **Correctness and security win** over everything else.
2. **Then KISS and YAGNI.**
3. **DRY vs KISS:** removing a duplicate that needs flags or many parameters costs more than the duplicate. Keep look-alike code that encodes different rules apart.
4. **DRY vs YAGNI:** don't build a generic helper for a duplicate you only expect. Write the second copy; extract when the third arrives, or when the copies must change together.
5. **OCP vs YAGNI:** keep code concrete until a real second case needs the extension point.

Record a deliberate exception where the next reader will look: a comment, an ADR, or the guide it belongs to (for example the API guide's Exceptions table).

Sources: [SOLID, DRY, KISS, YAGNI: design principles](https://geeksprogramming.com/key-principles-in-software-and-acronyms/#when-principles-collide) and [KISS, DRY, SOLID, YAGNI: a simple guide](https://medium.com/@hlfdev/kiss-dry-solid-yagni-a-simple-guide-to-some-principles-of-software-engineering-and-clean-code-05e60233c79f).
