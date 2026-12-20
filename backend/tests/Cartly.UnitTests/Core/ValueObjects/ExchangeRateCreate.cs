namespace Cartly.UnitTests.Core.ValueObjects;

public class ExchangeRateCreate
{
    [Fact]
    public void AcceptsARateMorePreciseThanEitherCurrency()
    {
        var rate = ExchangeRate.Create(Currency.USD, Currency.BRL, 5.4321m);

        rate.Rate.ShouldBe(5.4321m);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1.5")]
    public void ThrowsForARateThatIsNotMoreThanZero(string rate)
    {
        Should.Throw<ArgumentException>(() =>
            ExchangeRate.Create(
                Currency.USD,
                Currency.BRL,
                decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture)
            )
        );
    }

    [Fact]
    public void ThrowsForARateFromACurrencyToItself()
    {
        Should.Throw<ArgumentException>(() => ExchangeRate.Create(Currency.BRL, Currency.BRL, 1m));
    }
}
