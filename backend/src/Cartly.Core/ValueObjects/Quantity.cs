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

    /// <summary>
    /// A quantity from the outside world. The failure names no field; the caller knows which
    /// input the quantity came from.
    /// </summary>
    public static Result<Quantity> Create(decimal value, MeasurementUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (value <= 0)
        {
            return Result<Quantity>.Invalid(
                new ValidationError { ErrorMessage = "A quantity must be more than zero." }
            );
        }
        if (Math.Round(value, MaxDecimals) != value)
        {
            return Result<Quantity>.Invalid(
                new ValidationError
                {
                    ErrorMessage = $"A quantity can't have more than {MaxDecimals} decimal places.",
                }
            );
        }
        if (!unit.AllowsFraction && decimal.Truncate(value) != value)
        {
            return Result<Quantity>.Invalid(
                new ValidationError
                {
                    ErrorMessage = $"A quantity in {unit.Name} must be a whole number.",
                }
            );
        }
        return new Quantity(value, unit);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
        yield return Unit;
    }
}
