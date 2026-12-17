namespace Cartly.UnitTests.Core.ValueObjects;

public class MoneyTryCreate
{
    [Fact]
    public void GivesTheMoneyWhenItsValid()
    {
        Money.TryCreate(12.99m, Currency.BRL, out var money).ShouldBeTrue();

        money.ShouldBe(Money.Create(12.99m, Currency.BRL));
    }

    [Theory]
    [InlineData("12.999")]
    [InlineData("-1")]
    public void IsFalseForWhatCreateRefuses(string amount)
    {
        Money
            .TryCreate(
                decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture),
                Currency.BRL,
                out var money
            )
            .ShouldBeFalse();

        money.ShouldBeNull();
    }

    [Fact]
    public void ThrowsWithoutACurrency()
    {
        // Only a bug leaves the currency out: it's the list's, never the user's.
        Should.Throw<ArgumentNullException>(() => Money.TryCreate(1m, null!, out _));
    }
}
