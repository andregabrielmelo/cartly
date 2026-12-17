namespace Cartly.UnitTests.Core.ValueObjects;

public class MoneyCreate
{
    [Theory]
    [InlineData("0")]
    [InlineData("12.5")]
    [InlineData("12.99")]
    public void AcceptsAmountsWithinTheCurrencysDecimals(string amount)
    {
        var value = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);

        Money.Create(value, Currency.BRL).Amount.ShouldBe(value);
    }

    [Fact]
    public void ThrowsForMoreDecimalsThanTheCurrencyHasInsteadOfRounding()
    {
        Should.Throw<ArgumentException>(() => Money.Create(12.999m, Currency.BRL));
    }

    [Fact]
    public void ThrowsForANegativeAmount()
    {
        Should.Throw<ArgumentException>(() => Money.Create(-1m, Currency.BRL));
    }

    [Fact]
    public void RoundsComputedAmountsHalfAwayFromZero()
    {
        Money.Rounded(2.345m, Currency.BRL).Amount.ShouldBe(2.35m);
    }
}
