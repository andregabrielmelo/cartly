namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Splitting money by ratios (Fowler's allocate): the parts always add up to the whole.</summary>
public class MoneyAllocate
{
    private static Money Brl(decimal amount) => Money.Create(amount, Currency.BRL).ShouldSucceed();

    private static decimal[] Amounts(IReadOnlyList<Money> parts) =>
        [.. parts.Select(part => part.Amount)];

    [Fact]
    public void SplitsByRatiosAndHandsOutTheLeftoverCent()
    {
        Amounts(Brl(0.05m).Allocate(3, 7)).ShouldBe([0.02m, 0.03m]);
    }

    [Fact]
    public void SplitsEvenlyWithoutLosingACent()
    {
        var parts = Brl(10m).Allocate(1, 1, 1);

        Amounts(parts).ShouldBe([3.34m, 3.33m, 3.33m]);
        parts.Aggregate(Money.Zero(Currency.BRL), (sum, part) => sum.Add(part)).ShouldBe(Brl(10m));
    }

    [Fact]
    public void KeepsTheCurrency()
    {
        Money
            .Create(1m, Currency.USD)
            .ShouldSucceed()
            .Allocate(1, 1)
            .ShouldAllBe(part => part.Currency == Currency.USD);
    }

    [Fact]
    public void GivesNothingToAZeroRatio()
    {
        Amounts(Brl(0.03m).Allocate(0, 1, 1)).ShouldBe([0m, 0.02m, 0.01m]);
    }

    [Fact]
    public void SplitsANegativeAmount()
    {
        var parts = Brl(10m).Negate().Allocate(1, 1, 1);

        Amounts(parts).ShouldBe([-3.34m, -3.33m, -3.33m]);
    }

    [Fact]
    public void SplitsZero()
    {
        Amounts(Money.Zero(Currency.BRL).Allocate(1, 2)).ShouldBe([0m, 0m]);
    }

    [Fact]
    public void RefusesNoRatios()
    {
        Should.Throw<ArgumentException>(() => Brl(1m).Allocate());
    }

    [Fact]
    public void RefusesANegativeRatio()
    {
        Should.Throw<ArgumentException>(() => Brl(1m).Allocate(2, -1));
    }

    [Fact]
    public void RefusesRatiosThatAreAllZero()
    {
        Should.Throw<ArgumentException>(() => Brl(1m).Allocate(0, 0));
    }
}
