namespace Cartly.UnitTests.Core.ValueObjects;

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

        money.ShouldSucceed();
    }

    [Fact]
    public void RejectsMoreDecimalsThanTheCurrencyHasInsteadOfRounding()
    {
        Money.Create(12.999m, Currency.BRL).ShouldFailWith(ErrorType.Validation);
    }

    [Fact]
    public void RejectsANegativeAmount()
    {
        Money.Create(-1m, Currency.BRL).ShouldFailWith(ErrorType.Validation);
    }

    [Fact]
    public void RoundsComputedAmountsHalfAwayFromZero()
    {
        Money.Rounded(2.345m, Currency.BRL).Amount.ShouldBe(2.35m);
    }
}
