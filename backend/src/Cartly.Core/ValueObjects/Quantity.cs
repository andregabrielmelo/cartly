using System.Diagnostics.CodeAnalysis;
using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// An amount of something in a <see cref="MeasurementUnit"/>: more than zero, at most 3 decimals,
/// and a whole number for units counted in pieces or packs. A computed quantity that breaks those
/// rules (<see cref="ConvertTo"/>, <see cref="Times"/>) throws, and is never rounded. Quantities in units that don't convert to each other (pieces and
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
    /// A quantity the code knows is valid. Input nothing has checked goes through
    /// <see cref="TryCreate"/> (ADR 045).
    /// </summary>
    /// <exception cref="ArgumentException">The value breaks a quantity's rules.</exception>
    public static Quantity Create(decimal value, MeasurementUnit unit)
    {
        var brokenRule = BrokenRule(value, unit);
        return brokenRule is null
            ? new Quantity(value, unit)
            : throw new ArgumentException(brokenRule, nameof(value));
    }

    /// <summary>A quantity a user gave: false when it breaks a quantity's rules.</summary>
    public static bool TryCreate(
        decimal value,
        MeasurementUnit unit,
        [NotNullWhen(true)] out Quantity? quantity
    )
    {
        quantity = BrokenRule(value, unit) is null ? new Quantity(value, unit) : null;
        return quantity is not null;
    }

    /// <summary>This quantity in <paramref name="unit"/>: 1.5 kg is 1500 g.</summary>
    /// <exception cref="ArgumentException">
    /// It can't be written there exactly (0.5 g is 0.0005 kg, too precise).
    /// </exception>
    /// <exception cref="InvalidOperationException">The units don't convert to each other.</exception>
    public Quantity ConvertTo(MeasurementUnit unit)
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

    /// <summary>This quantity times <paramref name="factor"/>, such as doubling a recipe.</summary>
    /// <exception cref="ArgumentException">
    /// The result breaks a quantity's rules (1.5 times 3 pieces).
    /// </exception>
    public Quantity Times(decimal factor) => Create(Value * factor, Unit);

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

    private static string? BrokenRule(decimal value, MeasurementUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (value <= 0)
        {
            return "A quantity must be more than zero.";
        }
        if (Math.Round(value, MaxDecimals) != value)
        {
            return $"A quantity can't have more than {MaxDecimals} decimal places.";
        }
        return unit.AllowsFraction || decimal.Truncate(value) == value
            ? null
            : $"A quantity in {unit.Name} must be a whole number.";
    }

    private static int Compare(Quantity? left, Quantity? right) =>
        left is null ? (right is null ? 0 : -1) : left.CompareTo(right);
}
