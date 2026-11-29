using Ardalis.SmartEnum;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// The unit of an item's quantity. <see cref="ToBaseFactor"/> converts to the dimension's base
/// unit (piece, kilogram or liter), which the price per base unit is expressed in.
/// </summary>
public sealed class MeasurementUnit : SmartEnum<MeasurementUnit>
{
    public static readonly MeasurementUnit Piece = new(
        nameof(Piece),
        1,
        Dimension.Count,
        1m,
        false
    );
    public static readonly MeasurementUnit Pack = new(nameof(Pack), 2, Dimension.Count, 1m, false);
    public static readonly MeasurementUnit Kilogram = new(
        nameof(Kilogram),
        3,
        Dimension.Mass,
        1m,
        true
    );
    public static readonly MeasurementUnit Gram = new(
        nameof(Gram),
        4,
        Dimension.Mass,
        0.001m,
        true
    );
    public static readonly MeasurementUnit Liter = new(
        nameof(Liter),
        5,
        Dimension.Volume,
        1m,
        true
    );
    public static readonly MeasurementUnit Milliliter = new(
        nameof(Milliliter),
        6,
        Dimension.Volume,
        0.001m,
        true
    );

    private MeasurementUnit(
        string name,
        int value,
        Dimension dimension,
        decimal toBaseFactor,
        bool allowsFraction
    )
        : base(name, value)
    {
        Dimension = dimension;
        ToBaseFactor = toBaseFactor;
        AllowsFraction = allowsFraction;
    }

    public Dimension Dimension { get; }

    /// <summary>One of this unit in the base unit: 0.001 for grams (to kilograms).</summary>
    public decimal ToBaseFactor { get; }

    /// <summary>False for units counted in whole numbers, such as pieces and packs.</summary>
    public bool AllowsFraction { get; }
}
