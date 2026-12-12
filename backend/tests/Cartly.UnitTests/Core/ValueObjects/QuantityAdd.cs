namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Adding quantities of the same kind, in the finer of the two units.</summary>
public class QuantityAdd
{
    private static Quantity Of(decimal value, MeasurementUnit unit) =>
        Quantity.Create(value, unit).ShouldSucceed();

    [Fact]
    public void AddsQuantitiesInTheSameUnit()
    {
        Of(1m, MeasurementUnit.Kilogram)
            .Add(Of(0.5m, MeasurementUnit.Kilogram))
            .ShouldBe(Of(1.5m, MeasurementUnit.Kilogram));
    }

    [Fact]
    public void AddsMixedUnitsInTheFinerOne()
    {
        var sum = Of(1m, MeasurementUnit.Kilogram).Add(Of(500m, MeasurementUnit.Gram));

        sum.ShouldBe(Of(1500m, MeasurementUnit.Gram));
        Of(500m, MeasurementUnit.Gram)
            .Add(Of(1m, MeasurementUnit.Kilogram))
            .ShouldBe(Of(1500m, MeasurementUnit.Gram));
    }

    [Fact]
    public void ThrowsForUnitsOfAnotherKind()
    {
        Should.Throw<InvalidOperationException>(() =>
            Of(1m, MeasurementUnit.Liter).Add(Of(1m, MeasurementUnit.Kilogram))
        );
    }
}
