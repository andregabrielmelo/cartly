namespace Cartly.UnitTests.Core.ValueObjects;

public class QuantityCreate
{
    [Fact]
    public void AcceptsAFractionOfAUnitThatAllowsIt()
    {
        var quantity = Quantity.Create(0.5m, MeasurementUnit.Kilogram);

        quantity.Value.ShouldBe(0.5m);
        quantity.Unit.ShouldBe(MeasurementUnit.Kilogram);
    }

    [Fact]
    public void ThrowsForAFractionOfPieces()
    {
        Should.Throw<ArgumentException>(() => Quantity.Create(1.5m, MeasurementUnit.Piece));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.0001")]
    public void ThrowsForZeroNegativeOrTooPrecise(string value)
    {
        Should.Throw<ArgumentException>(() =>
            Quantity.Create(
                decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
                MeasurementUnit.Kilogram
            )
        );
    }
}
