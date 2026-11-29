using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>An item's price, and what it is the price of (<see cref="PriceBasis"/>).</summary>
public sealed class Price : ValueObject
{
    // For EF Core, which stores a price as a complex type and can't bind Money to a parameter.
    private Price()
    {
        Amount = null!;
    }

    public Price(Money amount, PriceBasis basis)
    {
        Amount = amount ?? throw new ArgumentNullException(nameof(amount));
        Basis = basis;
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

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Amount;
        yield return Basis;
    }
}
