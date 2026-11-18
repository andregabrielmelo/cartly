using Ardalis.SmartEnum;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>What an item's price is the price of.</summary>
public sealed class PriceBasis : SmartEnum<PriceBasis>
{
    /// <summary>The price of one unit of the quantity (R$ 12.99/kg): line total = price × quantity.</summary>
    public static readonly PriceBasis PerUnit = new(nameof(PerUnit), 1);

    /// <summary>The price of the whole line ("3 for R$ 10"): line total = price.</summary>
    public static readonly PriceBasis LineTotal = new(nameof(LineTotal), 2);

    private PriceBasis(string name, int value)
        : base(name, value) { }
}
