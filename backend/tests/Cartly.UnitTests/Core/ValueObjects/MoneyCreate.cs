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

        money.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void RejectsMoreDecimalsThanTheCurrencyHasInsteadOfRounding()
    {
        var result = Money.Create(12.999m, Currency.BRL);

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorCode.ShouldBe(MoneyErrors.TooManyDecimals);
    }

    [Fact]
    public void RejectsANegativeAmount()
    {
        var result = Money.Create(-1m, Currency.BRL);

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorCode.ShouldBe(MoneyErrors.Negative);
    }

    [Fact]
    public void RoundsComputedAmountsHalfAwayFromZero()
    {
        Money.Rounded(2.345m, Currency.BRL).Amount.ShouldBe(2.35m);
    }
}
