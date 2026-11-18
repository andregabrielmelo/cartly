using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ItemPriceLineTotal
{
    private static ItemPrice Price(decimal amount, PriceBasis basis) =>
        new(Money.Create(amount, Currency.BRL).Value, basis);

    private static Quantity Quantity(decimal value, MeasurementUnit unit) =>
        Cartly.Core.Aggregates.ShoppingListAggregate.Quantity.Create(value, unit).Value;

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

    [Fact]
    public void ExpressesAPerGramPriceAsAPricePerKilogram()
    {
        Price(0.02m, PriceBasis.PerUnit)
            .PricePerBaseUnit(Quantity(500m, MeasurementUnit.Gram))
            .ShouldBe(20m);
    }

    [Fact]
    public void DividesALineTotalByTheQuantityInBaseUnits()
    {
        Price(10m, PriceBasis.LineTotal)
            .PricePerBaseUnit(Quantity(500m, MeasurementUnit.Milliliter))
            .ShouldBe(20m);
    }

    [Fact]
    public void HasNoPricePerBaseUnitWithoutAQuantity()
    {
        Price(10m, PriceBasis.LineTotal).PricePerBaseUnit(null).ShouldBeNull();
    }
}
