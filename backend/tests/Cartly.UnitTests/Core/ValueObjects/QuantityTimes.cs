namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Scaling a quantity, which must still be a valid quantity.</summary>
public class QuantityTimes
{
    private static Quantity Of(decimal value, MeasurementUnit unit) =>
        Quantity.Create(value, unit).Value;

    [Fact]
    public void ScalesAQuantity()
    {
        Of(0.75m, MeasurementUnit.Kilogram)
            .Times(2m)
            .Value.ShouldBe(Of(1.5m, MeasurementUnit.Kilogram));
    }

    [Fact]
    public void RejectsAFractionOfPieces()
    {
        Of(3m, MeasurementUnit.Piece).Times(1.5m).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void RejectsAFactorThatIsNotMoreThanZero(string factor)
    {
        Of(1m, MeasurementUnit.Liter)
            .Times(decimal.Parse(factor, System.Globalization.CultureInfo.InvariantCulture))
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void RejectsAResultTooPrecise()
    {
        Of(0.001m, MeasurementUnit.Kilogram).Times(0.5m).Status.ShouldBe(ResultStatus.Invalid);
    }
}
