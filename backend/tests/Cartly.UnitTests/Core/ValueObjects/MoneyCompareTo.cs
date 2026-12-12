namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Ordering money: by amount, and only within one currency.</summary>
public class MoneyCompareTo
{
    private static Money Brl(decimal amount) => Money.Create(amount, Currency.BRL).ShouldSucceed();

    [Fact]
    public void OrdersByAmount()
    {
        Brl(1m).CompareTo(Brl(2m)).ShouldBeLessThan(0);
        Brl(2m).CompareTo(Brl(1m)).ShouldBeGreaterThan(0);
        Brl(2m).CompareTo(Brl(2.00m)).ShouldBe(0);
    }

    [Fact]
    public void OrdersNegativeAmountsBelowZero()
    {
        (Brl(1m).Negate() < Money.Zero(Currency.BRL)).ShouldBeTrue();
    }

    [Fact]
    public void OperatorsFollowTheAmount()
    {
        (Brl(1m) < Brl(2m)).ShouldBeTrue();
        (Brl(2m) <= Brl(2m)).ShouldBeTrue();
        (Brl(3m) > Brl(2m)).ShouldBeTrue();
        (Brl(2m) >= Brl(3m)).ShouldBeFalse();
    }

    [Fact]
    public void SortsAList()
    {
        List<Money> amounts = [Brl(3m), Brl(1m), Brl(2m)];

        amounts.Sort();

        amounts.ShouldBe([Brl(1m), Brl(2m), Brl(3m)]);
    }

    [Fact]
    public void SortsNullFirst()
    {
        Brl(1m).CompareTo(null).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void ThrowsWhenComparingDifferentCurrencies()
    {
        var dollars = Money.Create(1m, Currency.USD).ShouldSucceed();

        Should.Throw<InvalidOperationException>(() => Brl(2m).CompareTo(dollars));
        Should.Throw<InvalidOperationException>(() => Brl(2m) < dollars);
    }
}
