using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class QuantityCreate
{
    [Fact]
    public void AcceptsAFractionOfAUnitThatAllowsIt()
    {
        Quantity.Create(0.5m, MeasurementUnit.Kilogram).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void RejectsAFractionOfPieces()
    {
        Quantity.Create(1.5m, MeasurementUnit.Piece).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.0001")]
    public void RejectsZeroNegativeOrTooPrecise(string value)
    {
        Quantity
            .Create(
                decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
                MeasurementUnit.Kilogram
            )
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void ConvertsToBaseUnits()
    {
        Quantity.Create(500m, MeasurementUnit.Gram).Value.InBaseUnits.ShouldBe(0.5m);
    }
}
