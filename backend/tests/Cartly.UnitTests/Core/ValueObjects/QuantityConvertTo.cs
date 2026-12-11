namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>A quantity in another unit of the same kind, exact or rejected.</summary>
public class QuantityConvertTo
{
    private static Quantity Of(decimal value, MeasurementUnit unit) =>
        Quantity.Create(value, unit).Value;

    [Fact]
    public void ConvertsToAFinerUnit()
    {
        Of(1.5m, MeasurementUnit.Kilogram)
            .ConvertTo(MeasurementUnit.Gram)
            .Value.ShouldBe(Of(1500m, MeasurementUnit.Gram));
    }

    [Fact]
    public void ConvertsToACoarserUnitWhenExact()
    {
        Of(250m, MeasurementUnit.Milliliter)
            .ConvertTo(MeasurementUnit.Liter)
            .Value.ShouldBe(Of(0.25m, MeasurementUnit.Liter));
    }

    [Fact]
    public void RejectsAResultTooPreciseForTheUnit()
    {
        // 0.5 g is 0.0005 kg, more than 3 decimals.
        Of(0.5m, MeasurementUnit.Gram)
            .ConvertTo(MeasurementUnit.Kilogram)
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void ConvertsToItsOwnUnit()
    {
        Of(2m, MeasurementUnit.Pack)
            .ConvertTo(MeasurementUnit.Pack)
            .Value.ShouldBe(Of(2m, MeasurementUnit.Pack));
    }

    [Fact]
    public void ThrowsForAUnitOfAnotherKind()
    {
        Should.Throw<InvalidOperationException>(() =>
            Of(1m, MeasurementUnit.Piece).ConvertTo(MeasurementUnit.Kilogram)
        );
    }
}
