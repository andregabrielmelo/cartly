namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// The fields an item edit changes, like a PATCH: a field left null keeps its value, and the
/// <c>Clear*</c> flags remove an optional one. Only the fields sent change, so two people
/// editing different fields of one item don't overwrite each other.
/// </summary>
public sealed record ItemChanges
{
    public ItemName? Name { get; init; }

    public ItemCategory? Category { get; init; }

    public ItemNote? Note { get; init; }

    public bool ClearNote { get; init; }

    public Quantity? Quantity { get; init; }

    public bool ClearQuantity { get; init; }

    /// <summary>The new price amount, in the list's currency, with <see cref="PriceBasis"/>.</summary>
    public decimal? PriceAmount { get; init; }

    /// <summary>The basis for a new price; when only the basis is sent, the amount is kept.</summary>
    public PriceBasis? PriceBasis { get; init; }

    public bool ClearPrice { get; init; }

    /// <summary>Whether the edit touches what an item is, which only an active list allows.</summary>
    public bool ChangesDescription =>
        Name is not null || Category is not null || Note is not null || ClearNote;
}
