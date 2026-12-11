namespace Cartly.UnitTests.Core.ValueObjects;

public class MoneyNegate
{
    [Fact]
    public void FlipsTheSignAndKeepsTheCurrency()
    {
        var negated = Money.Create(3.25m, Currency.EUR).Value.Negate();

        negated.Amount.ShouldBe(-3.25m);
        negated.Currency.ShouldBe(Currency.EUR);
        negated.Negate().ShouldBe(Money.Create(3.25m, Currency.EUR).Value);
    }

    [Fact]
    public void LeavesZeroAtZero()
    {
        Money.Zero(Currency.BRL).Negate().IsZero.ShouldBeTrue();
    }
}
