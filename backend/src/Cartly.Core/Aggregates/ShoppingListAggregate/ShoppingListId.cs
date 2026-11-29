namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// A list's id: a UUIDv7 made by the application, not the database, so ids can't be guessed or
/// enumerated and a list is complete before it's saved (ADR 019).
/// </summary>
[ValueObject<Guid>]
public readonly partial struct ShoppingListId
{
    public static ShoppingListId New() => From(Guid.CreateVersion7());

    private static Validation Validate(Guid value) =>
        value == Guid.Empty ? Validation.Invalid("A list id can't be empty.") : Validation.Ok;
}
