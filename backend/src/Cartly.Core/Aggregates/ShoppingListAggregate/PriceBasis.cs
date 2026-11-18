namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>What an item's price is the price of. Stored by name.</summary>
public enum PriceBasis
{
    /// <summary>The price of one unit of the quantity (R$ 12.99/kg): line total = price × quantity.</summary>
    PerUnit = 1,

    /// <summary>The price of the whole line ("3 for R$ 10"): line total = price.</summary>
    LineTotal = 2,
}
