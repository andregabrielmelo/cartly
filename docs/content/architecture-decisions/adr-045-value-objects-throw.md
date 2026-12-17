---
title: "ADR 045: Value objects throw, and TryCreate checks user input"
weight: 450
---

# ADR 045: Value objects throw, and TryCreate checks user input

## Status
Accepted. Decided on 2026-12-16. Amends [ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}) (value objects throw instead of returning an `Error`), [ADR 041]({{< relref "architecture-decisions/adr-041-a-small-shared-kernel-package" >}}) (Core doesn't reference `Redakas.Results`) and [ADR 019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}}) (a value object's `Create`, and `EmailAddress.From`).

## Context
Cartly's rule of thumb for failures is who has to act on them: a result tells a user, an exception tells a developer. Value objects broke it. `Money.Create`, `Quantity.Create`, `ExchangeRate.Create` and `EmailAddress.Create` returned a `Result<T>` to every caller:
- **Most callers knew the value was valid.** The seed data, converters and tests unwrapped a result that could only fail through a bug, and the seed data threw by hand when it did.
- **One type had two ways in.** `EmailAddress` also had a `From` that threw, while Vogen's types (`ShoppingListName.From`) and `PhoneNumber`'s constructor always threw.
- **The domain wrote the API's messages.** A value object's `Error` went out as the problem's `detail`.

A few invalid values still come from users after request validation: an email with an `@` that isn't an address, 1.5 of an item counted in pieces, or a price with more decimals than the list's currency allows.

Alternatives considered:
- **Keep the results.** It works, but keeps the three costs.
- **Only throw, and catch the exception in the handler.** Every handler would repeat the `catch`, and one that forgot it would answer 500.
- **Share the checks between `Create` and `TryCreate`** in private methods, so `TryCreate` never throws inside. It avoids the cost of an exception, but the constructor then trusts its callers, and each type needs extra methods.
- **A `TryCreate` that returns a `Result<T>`.** It keeps the reason, but it's the old `Create` under a name that means a `bool` everywhere else in .NET (`TryParse`).
- **Aggregates return results too.** A full list is also something a user meets, so the rule of thumb points that way. Not done: [ADR 032]({{< relref "architecture-decisions/adr-032-domain-exceptions" >}}) chose exceptions so no caller can forget the check, and that still holds.

## Decision
**A value object built from an invalid value throws. Input a user gave is checked with `TryCreate`.**
- **The private constructor validates,** so each rule is written once and no instance can break it, including the ones arithmetic computes and EF Core loads. `Money`'s has the rules every amount follows; `Create` adds that a given amount isn't negative, since a difference may be.
- **`Create` throws the constructor's `ArgumentException`,** which names the broken rule, and never personal data, since exceptions are logged. `EmailAddress.From` is gone: `Create` does its job.
- **`TryCreate` is a `bool` with the value as an `out` parameter,** on the types a handler builds from user input: `Money`, `Quantity` and `EmailAddress`. It builds the value and turns the `ArgumentException` into `false`; a missing currency or unit is a bug, so it still throws. `ExchangeRate` gets one when a use case needs it.
- **The handler returns the `Error`,** from UseCases: `AccountErrors.InvalidEmail`, `ShoppingListErrors.ItemQuantityInvalid(unit)` and `ItemPriceInvalid(currency)`.
- **Computed values throw too.** `Quantity.ConvertTo` and `Times` return a `Quantity`, and throw when the result breaks its rules.
- **Core no longer references `Redakas.Results`;** UseCases does. `LayerDependencyTests.Core_ThrowsInsteadOfReturningResults` keeps it that way.
- **Vogen's types don't change.** `From` already throws, and endpoints call it after the request validator has checked the value.

## Consequences
- Code that knows a value is valid just builds it, and a wrong assumption fails at once with a stack trace.
- A handler that calls `Create` on unchecked input answers 500 instead of 400. The functional tests cover the emails and the item quantities.
- A refused input costs an exception inside `TryCreate`. Only what the request validators let through gets that far, so it's rare.
- A stored price or quantity that breaks a rule fails when it's read, so tightening a rule needs a migration of the old rows.
- `TryCreate` says no, not why, so a handler's message covers every rule the request validator leaves to it. Today that's one rule per value.
- The API's statuses don't change, and neither does any message a client can get today.
- A feature that scales or converts quantities a user typed will need a `TryTimes` or `TryConvertTo`.
