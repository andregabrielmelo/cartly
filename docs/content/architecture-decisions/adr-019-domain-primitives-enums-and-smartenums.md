---
title: "ADR 019: Domain primitives: Vogen for ids and values, enums for closed sets, SmartEnum only when values carry data"
weight: 190
---

# ADR 019: Domain primitives: Vogen for ids and values, enums for closed sets, SmartEnum only when values carry data

## Status
Accepted. Superseded in part by [ADR 037]({{< relref "architecture-decisions/adr-037-simple-list-and-money-model" >}}): `ShoppingListStatus`, `ShoppingListItemState`, `ShoppingListItemCategory`, `BudgetStatus`, `Dimension` and `PriceBasis` are gone, and `ShoppingListRole` (Owner, Member) is no longer stored. The rules below still apply to `Currency`, `MeasurementUnit` and any closed set that comes back from the backlog. Amended by [ADR 045]({{< relref "architecture-decisions/adr-045-value-objects-throw" >}}) (a value object's `Create` throws, and `EmailAddress.From` is gone).

**Update (Money and Quantity completed):** `MeasurementUnit` converts again, with each unit's `BaseUnit` (kilograms to grams, liters to milliliters, pieces and packs only to themselves) and `ToBaseFactor`, for `Quantity.ConvertTo`, `Add` and comparison. Two units convert when they share a base unit, so `Dimension` stays gone: the base unit already says which kind a unit is.

**Update (a structured email address):** `EmailAddress` is no longer one checked string, but a local part and a domain, shaped like `Money`: a private constructor, a `Create` that returns a `Result<T>` for outside input, and a `From` that throws, for stored addresses.
- It follows the everyday part of [RFC 5321](https://www.rfc-editor.org/rfc/rfc5321#section-4.1.2)'s mailbox syntax, which replaced RFC 822's: a dotted local part of at most 64 characters, a domain name of at least two labels, at most 254 characters in all. Quoted local parts, comments, address literals and non-ASCII characters are refused; an internationalized domain works in its `xn--` form. Supporting more would add rules no user has asked for (YAGNI).
- The local part is stored and sent to as typed, because only the receiving host may interpret it (RFC 5321, 2.3.11 and 2.4); equality ignores its case, as Identity's normalized email does, so it makes no second account. Nothing removes `+tags` or dots.
- Request validators keep FluentValidation's `EmailAddress()`, which only looks for an `@`. Commands carry the email as a `string`, and the handler calls `Create` and returns its error, as it does for `Money`, so what the validator lets through is a 400 with a `detail`. Before, such addresses either threw in the constructor (a 500) or created accounts that no email could reach.

## Context
Shopping lists need closed sets of values. A few carry data of their own: a currency has its minor units and symbol and rounds amounts, a unit has its dimension, a factor to its base unit, and whether it allows fractions. Most are just names: a list's status, an item's state or category, how a price applies, a member's role. The template uses Vogen for ids and single values (ADR 005), and [Ardalis.SmartEnum](https://github.com/ardalis/SmartEnum) only in UseCases, for `Role` and `Permission` (ADR 011), whose values each carry data (a role's permissions, a permission's claim).

A SmartEnum for a set that is only names is a class with nothing to add: a plain `enum` names its values, orders them, and EF can store it by name. A first version made every set a SmartEnum; this records the narrower rule.

The list's ids also need a choice: the template's `UserId` is a database identity (`int`), but an item added from a phone in the store should show at once and be safe to send twice, which needs an id the client can make.

## Decision
- **Vogen stays for ids and single values with an invariant**: `ShoppingListId` and `ShoppingListItemId` (`Guid`), `ShoppingListName` and `ShoppingListItemName` (1–100 characters), `StoreName` (≤ 100), `ShoppingListItemNote` (≤ 500).
- **Cartly's ids are UUIDv7s made by the application, not the database** (`Guid.CreateVersion7()`). A list's id can't be guessed or enumerated. An item's id may come from the client: adding an item with an id that's already on the list returns it unchanged, so a retried request never adds a second item. EF maps them with `ValueGeneratedNever()`, so a set id isn't mistaken for an existing row.
- **A plain `enum` by default**: `Dimension`, `PriceBasis`, `ShoppingListStatus`, `ShoppingListItemState`, `ShoppingListItemCategory` (its numbers are the order sections are shown in), `BudgetStatus` and `ShoppingListRole`. Small rules about a value are C# 14 extension members next to the enum, so they read like members: `item.State.IsChecked`, `ShoppingListItemState.For(isChecked, status)`, `role.CanEditItems`, `BudgetStatus.For(budget, planned, priced)`. Core guards enum arguments with `Guard.Against.EnumOutOfRange`, since any number casts to an enum.
- **A SmartEnum only when each value carries data**: `Currency` (`MinorUnits`, `Symbol`, `Round`, `Fits`) and `MeasurementUnit` (`Dimension`, `ToBaseFactor`, `AllowsFraction`). Core references `Ardalis.SmartEnum` for them, from the same family as the Result, Specification and GuardClauses packages it already uses. `Unit` is named `MeasurementUnit` because Mediator has a `Unit` type. An enum becomes a SmartEnum when its values start carrying data, not before.
- **Both are stored by name, never by number.** `Infrastructure/Data/Configurations/EnumEfCoreConverters` registers them for the whole model (`ConfigureConventions`): enums with EF's string conversion, SmartEnums with a converter on `Name`, each in a 32-character column. Rows stay readable (`'Kilogram'`, `'InCart'`), and reordering or renumbering values never changes stored data. The API also uses the names, and accepts only names (`ShoppingListRules.ParseEnum` refuses numbers such as `"3"`).
- **What isn't about one list is shared in Core:** the enums and SmartEnums in `Core/Enumerations` (`Currency`, `MeasurementUnit` with `Dimension`, `PriceBasis`, `BudgetStatus`) and the value objects in `Core/ValueObjects`, next to `EmailAddress` and `PhoneNumber` (`Money`, `Quantity`, `Price`). They describe money, amounts and prices, which the roadmap's price history, receipt import and pantry need too. What only a list means stays in its aggregate folder: `ShoppingListStatus`, `ShoppingListItemState`, `ShoppingListItemCategory` and `ShoppingListRole`. A concept moves out of an aggregate when a second aggregate needs it.
- **Money, quantity and price are `ValueObject`s** (`SharedKernel/ValueObject`) with a `Create` that returns `Result<T>`: `Money` rejects a negative amount or more decimals than the currency has (it never rounds input), and throws when amounts in different currencies are added, a programming error. Values computed from valid ones (`Money.Rounded`) round half away from zero, as receipts do. An item stores the parts (`quantity_value`, `quantity_unit`, `price_amount`, `price_basis`) and the derived `line_total` and `price_per_base_unit`, so reports can use plain SQL.

## Consequences
- Rules about a value live on or next to the value: `Currency.Fits`, `MeasurementUnit.AllowsFraction`, `ShoppingListItemState.For(isChecked, status)`.
- Renaming an enum or SmartEnum value is a data migration and an API change, since the name is stored and sent.
- Core depends on one more package; `LayerDependencyTests` doesn't restrict it.
- Item ids from clients must be unique per item, which UUIDv7s are; the server treats a repeated id as the same item, even if the rest of the request differs.
