namespace Cartly.UnitTests.Core.ValueObjects;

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
        var result = Quantity.Create(1.5m, MeasurementUnit.Piece);

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorCode.ShouldBe(QuantityErrors.NotWhole);
    }

    [Theory]
    [InlineData("0", QuantityErrors.NotPositive)]
    [InlineData("-1", QuantityErrors.NotPositive)]
    [InlineData("0.0001", QuantityErrors.TooManyDecimals)]
    public void RejectsZeroNegativeOrTooPrecise(string value, string errorCode)
    {
        var result = Quantity.Create(
            decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
            MeasurementUnit.Kilogram
        );

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorCode.ShouldBe(errorCode);
    }
}
