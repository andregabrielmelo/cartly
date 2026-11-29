using Cartly.Core.Enumerations;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ItemPriceLineTotal
{
    private static Price Price(decimal amount, PriceBasis basis) =>
        new(Money.Create(amount, Currency.BRL).Value, basis);

    private static Quantity Quantity(decimal value, MeasurementUnit unit) =>
        Cartly.Core.ValueObjects.Quantity.Create(value, unit).Value;

    [Fact]
    public void MultipliesAPerUnitPriceByTheQuantityAndRounds()
    {
        Price(12.99m, PriceBasis.PerUnit)
            .LineTotal(Quantity(0.355m, MeasurementUnit.Kilogram))
            .Amount.ShouldBe(4.61m);
    }

    [Fact]
    public void CountsAMissingQuantityAsOne()
    {
        Price(3.50m, PriceBasis.PerUnit).LineTotal(null).Amount.ShouldBe(3.50m);
    }

    [Fact]
    public void UsesALineTotalPriceAsIs()
    {
        Price(10m, PriceBasis.LineTotal)
            .LineTotal(Quantity(3m, MeasurementUnit.Piece))
            .Amount.ShouldBe(10m);
    }
}
