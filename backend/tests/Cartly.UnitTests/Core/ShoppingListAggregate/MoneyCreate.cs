using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class MoneyCreate
{
    [Theory]
    [InlineData("0")]
    [InlineData("12.5")]
    [InlineData("12.99")]
    public void AcceptsAmountsWithinTheCurrencysDecimals(string amount)
    {
        var money = Money.Create(
            decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture),
            Currency.BRL
        );

        money.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void RejectsMoreDecimalsThanTheCurrencyHasInsteadOfRounding()
    {
        Money.Create(12.999m, Currency.BRL).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void RejectsANegativeAmount()
    {
        Money.Create(-1m, Currency.BRL).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void ThrowsWhenAddingDifferentCurrencies()
    {
        var reais = Money.Create(1m, Currency.BRL).Value;
        var dollars = Money.Create(1m, Currency.USD).Value;

        Should.Throw<InvalidOperationException>(() => reais.Add(dollars));
    }

    [Fact]
    public void RoundsComputedAmountsHalfAwayFromZero()
    {
        Money.Rounded(2.345m, Currency.BRL).Amount.ShouldBe(2.35m);
    }
}
