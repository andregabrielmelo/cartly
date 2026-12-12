namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>Ordering quantities by amount, across units of the same kind.</summary>
public class QuantityCompareTo
{
    private static Quantity Of(decimal value, MeasurementUnit unit) =>
        Quantity.Create(value, unit).ShouldSucceed();

    [Fact]
    public void ComparesAcrossUnitsOfTheSameKind()
    {
        (Of(1m, MeasurementUnit.Kilogram) > Of(500m, MeasurementUnit.Gram)).ShouldBeTrue();
        (Of(500m, MeasurementUnit.Gram) < Of(1m, MeasurementUnit.Kilogram)).ShouldBeTrue();
    }

    [Fact]
    public void TheSameAmountInAnotherUnitComparesEqualButIsNotEqual()
    {
        var kilogram = Of(1m, MeasurementUnit.Kilogram);
        var grams = Of(1000m, MeasurementUnit.Gram);

        kilogram.CompareTo(grams).ShouldBe(0);
        (kilogram <= grams).ShouldBeTrue();
        (kilogram >= grams).ShouldBeTrue();
        // Shouldly compares IComparable values with CompareTo, so check Equals itself.
        kilogram.Equals(grams).ShouldBeFalse();
    }

    [Fact]
    public void SortsNullFirst()
    {
        Of(1m, MeasurementUnit.Piece).CompareTo(null).ShouldBeGreaterThan(0);
    }

    [Fact]
    public void ThrowsForUnitsOfAnotherKind()
    {
        Should.Throw<InvalidOperationException>(() =>
            Of(1m, MeasurementUnit.Pack).CompareTo(Of(1m, MeasurementUnit.Piece))
        );
    }
}
