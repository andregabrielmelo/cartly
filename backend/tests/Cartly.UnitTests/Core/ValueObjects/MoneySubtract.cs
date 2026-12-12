namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Subtracting money: within one currency, and the difference may be negative.</summary>
public class MoneySubtract
{
    private static Money Brl(decimal amount) => Money.Create(amount, Currency.BRL).ShouldSucceed();

    [Fact]
    public void SubtractsAmountsInTheSameCurrency()
    {
        Brl(10m).Subtract(Brl(2.50m)).ShouldBe(Brl(7.50m));
    }

    [Fact]
    public void GoesBelowZero()
    {
        var difference = Brl(10m).Subtract(Brl(12.50m));

        difference.Amount.ShouldBe(-2.50m);
        difference.IsNegative.ShouldBeTrue();
    }

    [Fact]
    public void ThrowsWhenSubtractingDifferentCurrencies()
    {
        var dollars = Money.Create(1m, Currency.USD).ShouldSucceed();

        Should.Throw<InvalidOperationException>(() => Brl(1m).Subtract(dollars));
    }
}
