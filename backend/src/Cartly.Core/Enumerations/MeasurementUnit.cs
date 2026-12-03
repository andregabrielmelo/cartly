using Ardalis.SmartEnum;

namespace Cartly.Core.Enumerations;

/// <summary>The unit of a <see cref="Quantity"/>: pieces and packs are counted whole, the rest can be fractions.</summary>
public sealed class MeasurementUnit : SmartEnum<MeasurementUnit>
{
    public static readonly MeasurementUnit Piece = new(nameof(Piece), 1, allowsFraction: false);

    public static readonly MeasurementUnit Pack = new(nameof(Pack), 2, allowsFraction: false);

    public static readonly MeasurementUnit Kilogram = new(
        nameof(Kilogram),
        3,
        allowsFraction: true
    );

    public static readonly MeasurementUnit Gram = new(nameof(Gram), 4, allowsFraction: true);

    public static readonly MeasurementUnit Liter = new(nameof(Liter), 5, allowsFraction: true);

    public static readonly MeasurementUnit Milliliter = new(
        nameof(Milliliter),
        6,
        allowsFraction: true
    );

    private MeasurementUnit(string name, int value, bool allowsFraction)
        : base(name, value) => AllowsFraction = allowsFraction;

    /// <summary>False for units counted in whole numbers, such as pieces and packs.</summary>
    public bool AllowsFraction { get; }
}
