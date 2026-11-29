using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// An amount of something in a <see cref="MeasurementUnit"/>: more than zero, at most 3 decimals,
/// and a whole number for units counted in pieces or packs.
/// </summary>
public sealed class Quantity : ValueObject
{
    public const int MaxDecimals = 3;

    private Quantity(decimal value, MeasurementUnit unit)
    {
        Value = value;
        Unit = unit;
    }

    public decimal Value { get; }

    public MeasurementUnit Unit { get; }

    /// <summary>The quantity in its dimension's base unit: 500 g is 0.5.</summary>
    public decimal InBaseUnits => Value * Unit.ToBaseFactor;

    /// <summary>
    /// A quantity from the outside world. The failure names no field; the caller knows which
    /// input the quantity came from.
    /// </summary>
    public static Result<Quantity> Create(decimal value, MeasurementUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (value <= 0)
        {
            return Invalid("A quantity must be more than zero.");
        }
        if (Math.Round(value, MaxDecimals) != value)
        {
            return Invalid($"A quantity can't have more than {MaxDecimals} decimal places.");
        }
        if (!unit.AllowsFraction && decimal.Truncate(value) != value)
        {
            return Invalid($"A quantity in {unit.Name} must be a whole number.");
        }
        return new Quantity(value, unit);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
        yield return Unit;
    }

    public Result<Quantity> ConvertTo(MeasurementUnit targetUnit)
    {
        ArgumentNullException.ThrowIfNull(targetUnit);

        if (Unit.Dimension != targetUnit.Dimension)
        {
            return Invalid($"Can't convert {Unit.Name} to {targetUnit.Name}.");
        }

        var baseValue = Value * Unit.ToBaseFactor;
        var convertedValue = baseValue / targetUnit.ToBaseFactor;

        return Create(convertedValue, targetUnit);
    }

    private static Result<Quantity> Invalid(string message) =>
        Result<Quantity>.Invalid(new ValidationError { ErrorMessage = message });
}
