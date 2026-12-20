namespace Cartly.UnitTests.Core.ValueObjects;

public class QuantityTryCreate
{
    [Fact]
    public void GivesTheQuantityWhenItsValid()
    {
        Quantity.TryCreate(0.5m, MeasurementUnit.Kilogram, out var quantity).ShouldBeTrue();

        quantity.ShouldBe(Quantity.Create(0.5m, MeasurementUnit.Kilogram));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.0001")]
    [InlineData("1.5")]
    public void IsFalseForWhatCreateRefuses(string value)
    {
        Quantity
            .TryCreate(
                decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
                MeasurementUnit.Piece,
                out var quantity
            )
            .ShouldBeFalse();

        quantity.ShouldBeNull();
    }

    [Fact]
    public void ThrowsWithoutAUnit()
    {
        // Only a bug leaves the unit out; a user's unknown unit is refused before this.
        Should.Throw<ArgumentNullException>(() => Quantity.TryCreate(1m, null!, out _));
    }
}
