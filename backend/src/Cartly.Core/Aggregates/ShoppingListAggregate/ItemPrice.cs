namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>An item's price, and what it is the price of (<see cref="PriceBasis"/>).</summary>
public sealed class ItemPrice : ValueObject
{
    public ItemPrice(Money amount, PriceBasis basis)
    {
        Amount = amount ?? throw new ArgumentNullException(nameof(amount));
        Basis = basis ?? throw new ArgumentNullException(nameof(basis));
    }

    public Money Amount { get; }

    public PriceBasis Basis { get; }

    /// <summary>
    /// The line's total. A per-unit price times the quantity, where a missing quantity counts as
    /// one; rounded to the currency, halves away from zero, as receipts are.
    /// </summary>
    public Money LineTotal(Quantity? quantity) =>
        Basis == PriceBasis.LineTotal
            ? Amount
            : Money.Rounded(Amount.Amount * (quantity?.Value ?? 1m), Amount.Currency);

    /// <summary>
    /// The price of one base unit (a piece, a kilogram or a liter), for comparing prices; null
    /// without a quantity, since the amount bought is unknown. Kept to 4 decimals.
    /// </summary>
    public decimal? PricePerBaseUnit(Quantity? quantity)
    {
        if (quantity is null)
        {
            return null;
        }
        var perBaseUnit =
            Basis == PriceBasis.PerUnit
                ? Amount.Amount / quantity.Unit.ToBaseFactor
                : Amount.Amount / quantity.InBaseUnits;
        return Math.Round(perBaseUnit, 4, MidpointRounding.AwayFromZero);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Amount;
        yield return Basis;
    }
}
