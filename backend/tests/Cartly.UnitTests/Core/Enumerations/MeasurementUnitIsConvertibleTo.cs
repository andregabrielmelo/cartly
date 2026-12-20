namespace Cartly.UnitTests.Core.Enumerations;

public class MeasurementUnitIsConvertibleTo
{
    [Fact]
    public void ConvertsBetweenUnitsOfMass()
    {
        MeasurementUnit.Kilogram.IsConvertibleTo(MeasurementUnit.Gram).ShouldBeTrue();
        MeasurementUnit.Gram.IsConvertibleTo(MeasurementUnit.Kilogram).ShouldBeTrue();
    }

    [Fact]
    public void ConvertsBetweenUnitsOfVolume()
    {
        MeasurementUnit.Liter.IsConvertibleTo(MeasurementUnit.Milliliter).ShouldBeTrue();
    }

    [Fact]
    public void DoesNotConvertMassToVolume()
    {
        MeasurementUnit.Kilogram.IsConvertibleTo(MeasurementUnit.Liter).ShouldBeFalse();
    }

    [Fact]
    public void DoesNotConvertPiecesToPacks()
    {
        MeasurementUnit.Piece.IsConvertibleTo(MeasurementUnit.Pack).ShouldBeFalse();
    }

    [Fact]
    public void EveryUnitConvertsToItsBaseUnit()
    {
        foreach (var unit in MeasurementUnit.List)
        {
            unit.IsConvertibleTo(unit.BaseUnit).ShouldBeTrue();
            unit.BaseUnit.ToBaseFactor.ShouldBe(1m);
        }
    }
}
