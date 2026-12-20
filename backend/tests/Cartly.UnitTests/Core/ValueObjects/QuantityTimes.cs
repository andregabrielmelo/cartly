namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Scaling a quantity, which must still be a valid quantity.</summary>
public class QuantityTimes
{
    private static Quantity Of(decimal value, MeasurementUnit unit) => Quantity.Create(value, unit);

    [Fact]
    public void ScalesAQuantity()
    {
        Of(0.75m, MeasurementUnit.Kilogram).Times(2m).ShouldBe(Of(1.5m, MeasurementUnit.Kilogram));
    }

    [Fact]
    public void ThrowsForAFractionOfPieces()
    {
        Should.Throw<ArgumentException>(() => Of(3m, MeasurementUnit.Piece).Times(1.5m));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void ThrowsForAFactorThatIsNotMoreThanZero(string factor)
    {
        Should.Throw<ArgumentException>(() =>
            Of(1m, MeasurementUnit.Liter)
                .Times(decimal.Parse(factor, System.Globalization.CultureInfo.InvariantCulture))
        );
    }

    [Fact]
    public void ThrowsForAResultTooPrecise()
    {
        Should.Throw<ArgumentException>(() => Of(0.001m, MeasurementUnit.Kilogram).Times(0.5m));
    }
}
