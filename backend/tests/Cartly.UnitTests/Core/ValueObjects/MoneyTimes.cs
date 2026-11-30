using Cartly.Core.Enumerations;

namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>A unit price times a quantity: a receipt's line total, rounded to the currency.</summary>
public class MoneyTimes
{
    private static Money Brl(decimal amount) => Money.Create(amount, Currency.BRL).Value;

    [Fact]
    public void MultipliesByAWeightAndRoundsToTheCurrency()
    {
        Brl(5.99m).Times(2.083m).Amount.ShouldBe(12.48m);
    }

    [Fact]
    public void MultipliesByACount()
    {
        Brl(5.99m).Times(2m).Amount.ShouldBe(11.98m);
    }

    [Fact]
    public void RoundsHalvesAwayFromZero()
    {
        // 0.25 × 0.5 = 0.125, which rounds up to 0.13, as receipts do.
        Brl(0.25m).Times(0.5m).Amount.ShouldBe(0.13m);
    }
}
