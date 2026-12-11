using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// An amount of something in a <see cref="MeasurementUnit"/>: more than zero, at most 3 decimals,
/// and a whole number for units counted in pieces or packs. A result that could break those rules
/// (<see cref="ConvertTo"/>, <see cref="Times"/>) goes through <see cref="Create"/> and is
/// rejected, not rounded. Quantities in units that don't convert to each other (pieces and
/// kilograms) are never added or compared: doing so is a programming error, so it throws.
/// </summary>
/// <remarks>
/// Equality is by value and unit, so 1 kg and 1000 g aren't equal; <see cref="CompareTo"/> says
/// they're the same amount.
/// </remarks>
public sealed class Quantity : ValueObject, IComparable<Quantity>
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
    /// A quantity from the outside world. The failure has an error code
    /// (<see cref="QuantityErrors"/>) and names no field: the client ties the code to the input.
    /// </summary>
    public static Result<Quantity> Create(decimal value, MeasurementUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (value <= 0)
        {
            return Result<Quantity>.Invalid(
                new ValidationError
                {
                    ErrorCode = QuantityErrors.NotPositive,
                    ErrorMessage = "A quantity must be more than zero.",
                }
            );
        }
        if (Math.Round(value, MaxDecimals) != value)
        {
            return Result<Quantity>.Invalid(
                new ValidationError
                {
                    ErrorCode = QuantityErrors.TooManyDecimals,
                    ErrorMessage = $"A quantity can't have more than {MaxDecimals} decimal places.",
                }
            );
        }
        if (!unit.AllowsFraction && decimal.Truncate(value) != value)
        {
            return Result<Quantity>.Invalid(
                new ValidationError
                {
                    ErrorCode = QuantityErrors.NotWhole,
                    ErrorMessage = $"A quantity in {unit.Name} must be a whole number.",
                }
            );
        }
        return new Quantity(value, unit);
    }

    /// <summary>
    /// This quantity in <paramref name="unit"/>: 1.5 kg is 1500 g. Invalid when it can't be written
    /// there exactly (0.5 g is 0.0005 kg, too precise).
    /// </summary>
    public Result<Quantity> ConvertTo(MeasurementUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (!Unit.IsConvertibleTo(unit))
        {
            throw new InvalidOperationException($"Can't convert {Unit.Name} to {unit.Name}.");
        }
        return Create(InBaseUnit / unit.ToBaseFactor, unit);
    }

    /// <summary>
    /// The sum, in the finer of the two units, where both are always exact: 1 kg and 500 g is
    /// 1500 g.
    /// </summary>
    public Quantity Add(Quantity other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (!Unit.IsConvertibleTo(other.Unit))
        {
            throw new InvalidOperationException($"Can't add {other.Unit.Name} to {Unit.Name}.");
        }
        var unit = other.Unit.ToBaseFactor < Unit.ToBaseFactor ? other.Unit : Unit;
        return new Quantity((InBaseUnit + other.InBaseUnit) / unit.ToBaseFactor, unit);
    }

    /// <summary>
    /// This quantity times <paramref name="factor"/>, such as doubling a recipe. Invalid when the
    /// result breaks a quantity's rules (1.5 times 3 pieces).
    /// </summary>
    public Result<Quantity> Times(decimal factor) => Create(Value * factor, Unit);

    /// <summary>
    /// Orders quantities by amount, whatever their units (500 g is less than 1 kg). Comparing
    /// units that don't convert is a programming error, so it throws; a null quantity sorts first.
    /// </summary>
    public int CompareTo(Quantity? other)
    {
        if (other is null)
        {
            return 1;
        }
        if (!Unit.IsConvertibleTo(other.Unit))
        {
            throw new InvalidOperationException(
                $"Can't compare {other.Unit.Name} with {Unit.Name}."
            );
        }
        return InBaseUnit.CompareTo(other.InBaseUnit);
    }

    // These hide ValueObject's operators, which compare component by component and so would
    // order 1 kg below 500 g.
    public static bool operator <(Quantity left, Quantity right) => Compare(left, right) < 0;

    public static bool operator <=(Quantity left, Quantity right) => Compare(left, right) <= 0;

    public static bool operator >(Quantity left, Quantity right) => Compare(left, right) > 0;

    public static bool operator >=(Quantity left, Quantity right) => Compare(left, right) >= 0;

    public override string ToString() =>
        $"{Value.ToString(System.Globalization.CultureInfo.InvariantCulture)} {Unit.Name}";

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
        yield return Unit;
    }

    private decimal InBaseUnit => Value * Unit.ToBaseFactor;

    private static int Compare(Quantity? left, Quantity? right) =>
        left is null ? (right is null ? 0 : -1) : left.CompareTo(right);
}
