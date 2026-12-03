namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// An item's id: a UUIDv7 the client may make itself, so adding an item is idempotent (a retried
/// add finds the item already there) and the app can show the item before the server answers.
/// </summary>
[ValueObject<Guid>]
public readonly partial struct ShoppingListItemId
{
    public static ShoppingListItemId New() => From(Guid.CreateVersion7());

    private static Validation Validate(Guid value) =>
        value == Guid.Empty ? Validation.Invalid("An item id can't be empty.") : Validation.Ok;
}
