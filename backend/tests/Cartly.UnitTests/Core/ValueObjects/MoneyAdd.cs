using Cartly.Core.Enumerations;

namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Adding money (a list's totals): exact, and only within one currency.</summary>
public class MoneyAdd
{
    [Fact]
    public void AddsAmountsInTheSameCurrency()
    {
        var sum = Money
            .Create(9.99m, Currency.BRL)
            .Value.Add(Money.Create(0.01m, Currency.BRL).Value);

        sum.ShouldBe(Money.Create(10m, Currency.BRL).Value);
    }

    [Fact]
    public void ThrowsWhenAddingDifferentCurrencies()
    {
        var reais = Money.Create(1m, Currency.BRL).Value;
        var dollars = Money.Create(1m, Currency.USD).Value;

        Should.Throw<InvalidOperationException>(() => reais.Add(dollars));
    }
}
