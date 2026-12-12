---
title: "The domain toolkit"
weight: 25
---

# The domain toolkit

## Overview
Four small libraries and one language feature shape how Core and UseCases are written:

| Library | What it gives Cartly | Referenced by |
|---|---|---|
| C# 15 unions (`SharedKernel/Results`, ADR 040; no package) | A `Result<T>` and `Result` that hold a value or an `Error` (a code, a description, a type), for expected failures instead of exceptions | Core (value objects' `Create`), UseCases (handlers), Web (`ResultExtensions`) |
| [Ardalis.SmartEnum](https://github.com/ardalis/SmartEnum) | Enums as classes, with behavior and data per value | Core (`Currency`, `MeasurementUnit`), UseCases (`Permission`, `Role`, `CacheProfile`) |
| [Ardalis.GuardClauses](https://github.com/ardalis/GuardClauses) | One-line argument checks that throw on programmer errors | SharedKernel, Core, Infrastructure, Web |
| [Ardalis.Specification](https://github.com/ardalis/Specification) | Named, reusable queries, and the generic repository that runs them | SharedKernel (`IRepository<T>`), so Core's specifications; Infrastructure's `EntityFrameworkRepository` (with `.EntityFrameworkCore`) |
| [Vogen](https://github.com/SteveDunn/Vogen) | Source-generated value objects: strongly typed ids and validated primitives | Core; Infrastructure's EF Core converters |

They enter at SharedKernel or Core, so every layer above uses them the same way. Ardalis.Result was the result type until ADR 040.

## Why Cartly uses it
They come from the templates Cartly builds on (ardalis/CleanArchitecture), and each removes a common class of bug:
- passing a `UserId` where a `ShoppingListId` was meant;
- an expected failure thrown and caught as an exception;
- a query copied with one `Include` missing;
- an invalid currency name stored as a string.

The decisions are [ADR 005]({{< relref "architecture-decisions/adr-005-vogen-strongly-typed-ids" >}}) for Vogen, [ADR 019]({{< relref "architecture-decisions/adr-019-domain-primitives-enums-and-smartenums" >}}) for primitives, enums and SmartEnums, and [ADR 009]({{< relref "architecture-decisions/adr-009-problem-details-error-contract" >}}) for how results become HTTP, and [ADR 040]({{< relref "architecture-decisions/adr-040-results-as-union-types" >}}) for the results themselves.

## Configuration
There's little to configure:
- **Vogen's EF Core converters** are declared once, in `Infrastructure/Data/Converters/VogenEfCoreConverters.cs`.
- **SmartEnums are stored by name** through `EnumEfCoreConverters`, in the same folder.
- **The repository** is `EntityFrameworkRepository<T>`, Ardalis.Specification's `RepositoryBase<T>`, registered as `IRepository<T>` in `InfrastructureServiceExtensions`.
- **Results become HTTP** only in `Web/Extensions/ResultExtensions.cs`.

## Usage in Cartly

### Results
Handlers return a `Result<T>` (a value or an `Error`) or a `Result` (`Success` or an `Error`) for every outcome a caller should expect. Both are C# 15 unions in `SharedKernel/Results`: a value or an error converts to them implicitly, and code reads them with `switch` or with `IsSuccess`, `Error` and `GetValue()`. Errors are made with `Result`'s factory for their type (`Result.NotFound(description)`), and success without a value is `Result.Success`. The errors they return often are ready-made, with their type and description, kept in UseCases next to the use cases. An aggregate's own rules aren't results: it throws a `DomainException` (ADR 032), which Web answers as a 409.

`backend/src/Cartly.UseCases/ShoppingLists/ShoppingListErrors.cs`:
```csharp
public static readonly Error NotFound = Result.NotFound(
    "This list doesn't exist or isn't shared with you."
);
```

`backend/src/Cartly.SharedKernel/Results/Result.cs`:
```csharp
public union Result(Success, Error)
// ...

[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))]
public union Result<T>(T, Error)
```

Value objects validate input from the outside world with `Create` methods that return a `Result<T>`, with an `Invalid` error from their own `<ValueObject>Errors` (`MoneyErrors`, `QuantityErrors`, in the value object's folder) when the input breaks a rule. The use case passes the error on, and the client gets its description as the 400's `detail`.

`backend/src/Cartly.UseCases/ShoppingListItems/Add/AddShoppingListItemHandler.cs`:
```csharp
var created = Quantity.Create(
    command.Quantity.Value,
    command.Unit ?? MeasurementUnit.Piece
);
if (!created.IsSuccess)
{
    return created.Error;
}
quantity = created.GetValue();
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

`backend/src/Cartly.Core/ValueObjects/Money/Money.cs`:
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
  - a user's bad input is a validator in Web, then an `Invalid` error from the domain;
  - a broken rule the caller can act on is another `Error` (`NotFound`, `Forbidden`, `Conflict`), from `<Aggregate>Errors`;
  - a bug is a guard that throws.
- **An error is its message and type,** with no code: tests compare it with the ready-made error (`ShouldFailWith(UserErrors.NotFound)`), and clients decide by the status, never the text.
- **Every id and constrained primitive is a Vogen type** (`UserId`, `ShoppingListName`), and its converter goes in `VogenEfCoreConverters`.
- **A plain `enum` by default** (`ShoppingListRole`); **a SmartEnum only when each value carries data** (`Currency` with its minor units, `MeasurementUnit` with its dimension). ADR 019 has the rule. Renaming a value of either is a data migration and an API change, since the name is stored and sent.
- **Load aggregates through specifications,** not ad hoc `Include`s.
- **Write explicit null checks** (`is null`, `is not null`), never `x is { } y`. `CodeStyleTests` checks it.

## Gotchas and limitations
- **`Unexpected` and `Unavailable` errors become a generic 500 or 503,** with no details for the caller. Log the details in the handler before returning them.
- **Vogen deserialization skips `Validate`** for ids marked `DeserializationStrictness.AllowAnything` (`UserId`), because EF Core's temporary keys are negative. `UserId.From(...)` in code still validates.
- **SmartEnum lookups throw** for an unknown name (`FromName`). Validators check names with `TryFromName` first, so a bad unit is a 400, not a 500.
- **Error descriptions reach the client** (except `Unexpected` and `Unavailable`). Write them for the user, and never put internal details in them.
- **A `default(Result<T>)` holds no case:** `Value` is null, and `ResultExtensions` throws for it. Always return a value or an error.
- **Two object cases need the structural classifier.** System.Text.Json's default union classifier can't tell a DTO from an `Error` (both are JSON objects), so `Result<T>` names `JsonUnionTypeStructuralClassifier`; an `Error` itself doesn't deserialize (private constructor), which is fine since errors are never cached.

## Further reading
- [Patterns]({{< relref "architecture/patterns" >}}): Result, guard clauses, specifications, smart enums and value objects in context.
- [Money and units]({{< relref "further-reading#money-and-units" >}}) in Further reading: Fowler's Money, Quantity and Value Object.
- Each library's README, linked in the overview.
