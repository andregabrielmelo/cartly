---
title: "ADR 019: Domain primitives: Vogen for ids and single values, SmartEnum for closed sets"
weight: 190
---

# ADR 019: Domain primitives: Vogen for ids and single values, SmartEnum for closed sets

## Status
Accepted.

## Context
Shopping lists need closed sets of values that carry behavior: a currency knows its minor units and rounds amounts, a unit knows its dimension and how to convert to its base unit, an item's state knows whether it counts as checked. The template uses Vogen for ids and single values (ADR 005), and [Ardalis.SmartEnum](https://github.com/ardalis/SmartEnum) only in UseCases, for `Role` and `Permission` (ADR 011). C# enums can't carry this behavior without switch statements spread across the code, and would be stored as numbers.

The list's ids also need a choice: the template's `UserId` is a database identity (`int`), but an item added from a phone in the store should show at once and be safe to send twice, which needs an id the client can make.

## Decision
- **Vogen stays for ids and single values with an invariant**: `ShoppingListId` and `ShoppingListItemId` (`Guid`), `ShoppingListName` and `ItemName` (1–100 characters), `StoreName` (≤ 100), `ItemNote` (≤ 500).
- **Cartly's ids are UUIDv7s made by the application, not the database** (`Guid.CreateVersion7()`). A list's id can't be guessed or enumerated. An item's id may come from the client: adding an item with an id that's already on the list returns it unchanged, so a retried request never adds a second item. EF maps them with `ValueGeneratedNever()`, so a set id isn't mistaken for an existing row.
- **SmartEnum for closed sets with behavior, now in Core too**: `Currency`, `MeasurementUnit` (with `Dimension`, a plain enum), `PriceBasis`, `ListStatus`, `ItemState`, `ItemCategory`, `BudgetStatus` and `ListRole`. Core references `Ardalis.SmartEnum`, from the same family as the Result, Specification and GuardClauses packages it already uses. `Unit` is named `MeasurementUnit` because Mediator has a `Unit` type.
- **Stored by `Name`, never by value.** `Infrastructure/Data/Configurations/SmartEnumEfCoreConverters` registers one converter per SmartEnum for the whole model (`ConfigureConventions`), with a 32-character column. Rows stay readable (`'Kilogram'`, `'InCart'`), and reordering or renumbering values never changes stored data. The API also uses the names.
- **What isn't about lists lives in `Core/ValueObjects`**, next to `EmailAddress` and `PhoneNumber`: `Currency`, `Money`, `MeasurementUnit`, `Dimension` and `Quantity` describe money and amounts, and the roadmap's price history, receipt import and pantry need them too. What only a list means stays in its aggregate folder: `ListStatus`, `ItemState`, `ItemCategory`, `BudgetStatus`, `ListRole`, and `PriceBasis` with `ItemPrice` (how a list item is priced). A concept moves to `Core/ValueObjects` when a second aggregate needs it.
- **Money, quantity and price are `ValueObject`s** (`SharedKernel/ValueObject`) with a `Create` that returns `Result<T>`: `Money` rejects a negative amount or more decimals than the currency has (it never rounds input), and throws when amounts in different currencies are added, a programming error. Values computed from valid ones (`Money.Rounded`) round half away from zero, as receipts do. An item stores the parts (`quantity_value`, `quantity_unit`, `price_amount`, `price_basis`) and the derived `line_total` and `price_per_base_unit`, so reports can use plain SQL.

## Consequences
- Rules about a value live on the value: `Currency.Fits`, `MeasurementUnit.AllowsFraction`, `ItemState.For(isChecked, status)`.
- Renaming a SmartEnum value is a data migration, since the name is stored and sent.
- Core depends on one more package; `LayerDependencyTests` doesn't restrict it.
- Item ids from clients must be unique per item, which UUIDv7s are; the server treats a repeated id as the same item, even if the rest of the request differs.
