namespace Cartly.UnitTests.Core.ValueObjects;

public class ExchangeRateCreate
{
    [Fact]
    public void AcceptsARateMorePreciseThanEitherCurrency()
    {
        var rate = ExchangeRate.Create(Currency.USD, Currency.BRL, 5.4321m);

        rate.IsSuccess.ShouldBeTrue();
        rate.Value.Rate.ShouldBe(5.4321m);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1.5")]
    public void RejectsARateThatIsNotMoreThanZero(string rate)
    {
        ExchangeRate
            .Create(
                Currency.USD,
                Currency.BRL,
                decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture)
            )
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void RejectsARateFromACurrencyToItself()
    {
        ExchangeRate.Create(Currency.BRL, Currency.BRL, 1m).Status.ShouldBe(ResultStatus.Invalid);
    }
}
