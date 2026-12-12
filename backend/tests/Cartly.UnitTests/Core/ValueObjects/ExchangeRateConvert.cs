namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Converting money with a rate: rounded to the target currency, as receipts are.</summary>
public class ExchangeRateConvert
{
    private static readonly ExchangeRate UsdToBrl = ExchangeRate
        .Create(Currency.USD, Currency.BRL, 5.4321m)
        .ShouldSucceed();

    [Fact]
    public void ConvertsToTheTargetCurrencyAndRounds()
    {
        // 10.00 × 5.4321 = 54.321, which rounds to 54.32.
        var converted = UsdToBrl.Convert(Money.Create(10m, Currency.USD).ShouldSucceed());

        converted.ShouldBe(Money.Create(54.32m, Currency.BRL).ShouldSucceed());
    }

    [Fact]
    public void RoundsHalvesAwayFromZero()
    {
        var rate = ExchangeRate.Create(Currency.USD, Currency.EUR, 0.5m).ShouldSucceed();

        // 0.05 × 0.5 = 0.025, which rounds up to 0.03.
        rate.Convert(Money.Create(0.05m, Currency.USD).ShouldSucceed()).Amount.ShouldBe(0.03m);
    }

    [Fact]
    public void ThrowsForAnAmountInAnotherCurrency()
    {
        Should.Throw<InvalidOperationException>(() =>
            UsdToBrl.Convert(Money.Create(1m, Currency.BRL).ShouldSucceed())
        );
    }
}
