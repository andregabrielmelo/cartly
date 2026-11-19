namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// The fields an item edit changes, like a PATCH: a field left unspecified keeps its value, and
/// an optional one given <c>null</c> is removed. Only the fields given change, so two people
/// editing different fields of one item don't overwrite each other. The name and category can
/// be changed but never removed.
/// </summary>
public sealed record ShoppingListItemChanges
{
    public Optional<ShoppingListItemName> Name { get; init; }

    public Optional<ShoppingListItemCategory> Category { get; init; }

    /// <summary>A new note, or <c>null</c> to remove it.</summary>
    public Optional<ShoppingListItemNote?> Note { get; init; }

    /// <summary>A new quantity, or <c>null</c> to remove it.</summary>
    public Optional<Quantity?> Quantity { get; init; }

    /// <summary>A whole new price (amount and basis) in the list's currency, or <c>null</c> to remove it.</summary>
    public Optional<Price?> Price { get; init; }

    /// <summary>Whether the edit touches what an item is, which only an active list allows.</summary>
    public bool ChangesDescription => Name.IsSpecified || Category.IsSpecified || Note.IsSpecified;
}
