using Cartly.Core.Enumerations;

namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>The unit price for a total someone typed, rounded to the currency.</summary>
public class MoneyPerUnit
{
    [Fact]
    public void DividesTheTotalByTheQuantity()
    {
        Money.PerUnit(15m, 3m, Currency.BRL).Amount.ShouldBe(5m);
    }

    [Fact]
    public void RoundsToTheCurrencySoTheLineTotalMayDifferByAMinorUnit()
    {
        var unitPrice = Money.PerUnit(10m, 3m, Currency.BRL);

        unitPrice.Amount.ShouldBe(3.33m);
        unitPrice.Times(3m).Amount.ShouldBe(9.99m);
    }

    [Fact]
    public void RefusesAQuantityOfZero()
    {
        Should.Throw<ArgumentException>(() => Money.PerUnit(10m, 0m, Currency.BRL));
    }
}
