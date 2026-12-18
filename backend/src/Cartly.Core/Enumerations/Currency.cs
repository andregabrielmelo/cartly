using Ardalis.SmartEnum;

namespace Cartly.Core.Enumerations;

/// <summary>
/// A currency Cartly supports, with how many decimals its amounts have and how they round.
/// Amounts in different currencies are never added together: a shopping list, for one, has a
/// single currency (ADR 019). Stored by <see cref="SmartEnum{TEnum, TValue}.Name"/>, the ISO 4217 code.
/// </summary>
public sealed class Currency : SmartEnum<Currency>
{
    public static readonly Currency BRL = new(nameof(BRL), 1, minorUnits: 2, symbol: "R$");
    public static readonly Currency USD = new(nameof(USD), 2, minorUnits: 2, symbol: "$");
    public static readonly Currency EUR = new(nameof(EUR), 3, minorUnits: 2, symbol: "€");

    private Currency(string name, int value, int minorUnits, string symbol)
        : base(name, value)
    {
        MinorUnits = minorUnits;
        Symbol = symbol;
    }

    /// <summary>The ISO 4217 code, such as <c>BRL</c>.</summary>
    public string Code => Name;

    /// <summary>How many decimal places an amount may have: 2 for cents.</summary>
    public int MinorUnits { get; }

    /// <summary>Graphic sign used to represent a monetary unit, such as <c>R$</c>.</summary>
    public string Symbol { get; }

    /// <summary>Rounds as receipts do: to the minor unit, halves away from zero.</summary>
    public decimal Round(decimal amount) =>
        Math.Round(amount, MinorUnits, MidpointRounding.AwayFromZero);

    /// <summary>Whether <paramref name="amount"/> has no more decimals than the currency allows.</summary>
    public bool Fits(decimal amount) => Round(amount) == amount;
}
