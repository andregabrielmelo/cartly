using Ardalis.SmartEnum;

namespace Cartly.Core.Enumerations;

/// <summary>
/// The unit of a <see cref="Quantity"/>: pieces and packs are counted whole, the rest can be
/// fractions. A unit converts to another when both have the same <see cref="BaseUnit"/>: mass to
/// grams, volume to milliliters. Pieces and packs convert to nothing else, since a pack's number
/// of pieces isn't known.
/// </summary>
public sealed class MeasurementUnit : SmartEnum<MeasurementUnit>
{
    public static readonly MeasurementUnit Piece = new(nameof(Piece), 1, allowsFraction: false);

    public static readonly MeasurementUnit Pack = new(nameof(Pack), 2, allowsFraction: false);

    public static readonly MeasurementUnit Kilogram = new(
        nameof(Kilogram),
        3,
        allowsFraction: true,
        baseUnitName: nameof(Gram),
        toBaseFactor: 1000m
    );

    public static readonly MeasurementUnit Gram = new(nameof(Gram), 4, allowsFraction: true);

    public static readonly MeasurementUnit Liter = new(
        nameof(Liter),
        5,
        allowsFraction: true,
        baseUnitName: nameof(Milliliter),
        toBaseFactor: 1000m
    );

    public static readonly MeasurementUnit Milliliter = new(
        nameof(Milliliter),
        6,
        allowsFraction: true
    );

    // The base unit is kept by name and looked up when asked for, because a unit may be declared
    // before its base (Kilogram before Gram), when the base's field is still null.
    private readonly string _baseUnitName;

    private MeasurementUnit(
        string name,
        int value,
        bool allowsFraction,
        string? baseUnitName = null,
        decimal toBaseFactor = 1m
    )
        : base(name, value)
    {
        AllowsFraction = allowsFraction;
        _baseUnitName = baseUnitName ?? name;
        ToBaseFactor = toBaseFactor;
    }

    /// <summary>False for units counted in whole numbers, such as pieces and packs.</summary>
    public bool AllowsFraction { get; }

    /// <summary>The unit this one converts through: grams for kilograms, itself for a base unit.</summary>
    public MeasurementUnit BaseUnit => FromName(_baseUnitName);

    /// <summary>How many base units one of this unit is: 1000 for kilograms, 1 for a base unit.</summary>
    public decimal ToBaseFactor { get; }

    /// <summary>Whether a quantity in this unit can be expressed in <paramref name="other"/>.</summary>
    public bool IsConvertibleTo(MeasurementUnit other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return BaseUnit == other.BaseUnit;
    }
}
