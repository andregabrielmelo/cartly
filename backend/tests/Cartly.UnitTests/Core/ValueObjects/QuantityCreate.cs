namespace Cartly.UnitTests.Core.ValueObjects;

public class QuantityCreate
{
    [Fact]
    public void AcceptsAFractionOfAUnitThatAllowsIt()
    {
        Quantity.Create(0.5m, MeasurementUnit.Kilogram).ShouldSucceed();
    }

    [Fact]
    public void RejectsAFractionOfPieces()
    {
        Quantity.Create(1.5m, MeasurementUnit.Piece).ShouldFailWith(ErrorType.Validation);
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
            .ShouldFailWith(ErrorType.Validation);
    }
}
