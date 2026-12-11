---
title: "The domain toolkit"
weight: 25
---

# The domain toolkit

## Overview
Five small libraries shape how Core and UseCases are written:

| Library | What it gives Cartly | Referenced by |
|---|---|---|
| [Ardalis.Result](https://github.com/ardalis/Result) | A `Result` and `Result<T>` that carry success or an expected failure (not found, forbidden, invalid, conflict) instead of exceptions | Core (value objects' `Create`), UseCases (handlers), Web (`ResultExtensions`) |
| [Ardalis.SmartEnum](https://github.com/ardalis/SmartEnum) | Enums as classes, with behavior and data per value | Core (`Currency`, `MeasurementUnit`), UseCases (`Permission`, `Role`, `CacheProfile`) |
| [Ardalis.GuardClauses](https://github.com/ardalis/GuardClauses) | One-line argument checks that throw on programmer errors | SharedKernel, Core, Infrastructure, Web |
| [Ardalis.Specification](https://github.com/ardalis/Specification) | Named, reusable queries, and the generic repository that runs them | SharedKernel (`IRepository<T>`), so Core's specifications; Infrastructure's `EntityFrameworkRepository` (with `.EntityFrameworkCore`) |
| [Vogen](https://github.com/SteveDunn/Vogen) | Source-generated value objects: strongly typed ids and validated primitives | Core; Infrastructure's EF Core converters |

They enter at SharedKernel or Core, so every layer above uses them the same way.

## Why Cartly uses it
They come from the templates Cartly builds on (ardalis/CleanArchitecture), and each removes a common class of bug:
- passing a `UserId` where a `ShoppingListId` was meant;
- an expected failure thrown and caught as an exception;
- a query copied with one `Include` missing;
- an invalid currency name stored as a string.

The decisions are [ADR 005]({{< relref "architecture-decisions/adr-005-vogen-strongly-typed-ids" >}}) for Vogen, [ADR 019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}}) for primitives, enums and SmartEnums, and [ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}}) for how results become HTTP.

## Configuration
There's little to configure:
- **Vogen's EF Core converters** are declared once, in `Infrastructure/Data/Converters/VogenEfCoreConverters.cs`.
- **SmartEnums are stored by name** through `EnumEfCoreConverters`, in the same folder.
- **The repository** is `EntityFrameworkRepository<T>`, Ardalis.Specification's `RepositoryBase<T>`, registered as `IRepository<T>` in `InfrastructureServiceExtensions`.
- **Results become HTTP** only in `Web/Extensions/ResultExtensions.cs`.

## Usage in Cartly

### Ardalis.Result
Handlers return a `Result` for every outcome a caller should expect. The ones they return often are ready-made results, with their status and message, kept in UseCases next to the use cases. An aggregate's own rules aren't results: it throws a `DomainException` (ADR 032), which Web answers as a 409.

`backend/src/Cartly.UseCases/ShoppingLists/ShoppingListErrors.cs`:
```csharp
public static readonly Result NotFound = Result.NotFound(
    "This list doesn't exist or isn't shared with you."
);
```

Value objects validate input from the outside world with `Create` methods that return a `Result<T>`. The failure carries an error code (`MoneyErrors`, `QuantityErrors`) and names no request field, because the value object doesn't know which field the value came from. The 400 problem lists the messages by code in `codes`, and the frontend's form ties each code to its field.

`backend/src/Cartly.UseCases/ShoppingLists/AddShoppingListItem/AddShoppingListItemHandler.cs`:
```csharp
var created = Quantity.Create(
    command.Quantity.Value,
    command.Unit ?? MeasurementUnit.Piece
);
```

### Ardalis.SmartEnum
A SmartEnum is a closed set of values that each carry data. `Currency` knows its minor units and symbol, so rounding always comes from the currency and never from a hard-coded 2. `MeasurementUnit`, `Permission`, `Role` and `CacheProfile` are SmartEnums too; sets that are only names stay plain enums.

`backend/src/Cartly.Core/Enumerations/Currency.cs`:
```csharp
public sealed class Currency : SmartEnum<Currency>
{
    public static readonly Currency BRL = new(nameof(BRL), 1, minorUnits: 2, symbol: "R$");
    public static readonly Currency USD = new(nameof(USD), 2, minorUnits: 2, symbol: "$");
    public static readonly Currency EUR = new(nameof(EUR), 3, minorUnits: 2, symbol: "€");
```

### Ardalis.GuardClauses
Guards check arguments that only a bug could get wrong, and throw. They're used in SharedKernel, Core and Infrastructure. Bad input from a user is never a guard's job: that's a validator's or a `Result`'s.

`backend/src/Cartly.Core/ValueObjects/Money.cs`:
```csharp
public static Money Zero(Currency currency) => new(0m, Guard.Against.Null(currency));
```

### Ardalis.Specification
A specification is a named query that lives with its aggregate. The one that loads a list for any change always includes its items and members, so every handler sees the whole aggregate.

`backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/Specifications/ShoppingListByIdSpecification.cs`:
```csharp
Query
    .Where(list => list.Id == id)
    .Include(list => list.Items)
    .Include(list => list.Members);
```

### Vogen
Vogen generates a value object from a small partial struct: equality, conversions, and serialization for JSON and EF Core. The `Validate` method runs on every `From(...)`, so an invalid value can't be built.

Shopping-list ids are UUIDv7s made by the application. A client can therefore create an item's id itself, and adding the same item twice adds it once. User ids are database identities instead.

`backend/src/Cartly.Core/Aggregates/ShoppingListAggregate/ShoppingListId.cs`:
```csharp
[ValueObject<Guid>]
public readonly partial struct ShoppingListId
{
    public static ShoppingListId New() => From(Guid.CreateVersion7());
```

## Project conventions
- **Pick the tool by who made the mistake:**
  - a user's bad input is a validator in Web, then a `Result.Invalid` from the domain;
  - a broken rule the caller can act on is another `Result` (`NotFound`, `Forbidden`, `Conflict`);
  - a bug is a guard that throws.
- **Give a value object's errors a code, never a request field name.** The client ties the code to its field.
- **Every id and constrained primitive is a Vogen type** (`UserId`, `ShoppingListName`), and its converter goes in `VogenEfCoreConverters`.
- **A plain `enum` by default** (`ShoppingListRole`); **a SmartEnum only when each value carries data** (`Currency` with its minor units, `MeasurementUnit` with its dimension). ADR 019 has the rule. Renaming a value of either is a data migration and an API change, since the name is stored and sent.
- **Load aggregates through specifications,** not ad hoc `Include`s.
- **Write explicit null checks** (`is null`, `is not null`), never `x is { } y`. `CodeStyleTests` checks it.

## Gotchas and limitations
- **`Result.Error()` and `Result.Unavailable()` become a generic 500 or 503,** with no details for the caller. Log the details in the handler before returning them.
- **Vogen deserialization skips `Validate`** for ids marked `DeserializationStrictness.AllowAnything` (`UserId`), because EF Core's temporary keys are negative. `UserId.From(...)` in code still validates.
- **SmartEnum lookups throw** for an unknown name (`FromName`). Validators check names with `TryFromName` first, so a bad unit is a 400, not a 500.
- **`Result` messages reach the client.** Write them for the user, and never put internal details in them.
- **Ardalis.Result's `PagedResult<T>`** collides with Cartly's own `UseCases.PagedResult<T>` where both namespaces are imported; write the full name in Web.

## Further reading
- [Patterns]({{< relref "architecture/patterns" >}}): Result, guard clauses, specifications, smart enums and value objects in context.
- [Money and units]({{< relref "further-reading#money-and-units" >}}) in Further reading: Fowler's Money, Quantity and Value Object.
- Each library's README, linked in the overview.
