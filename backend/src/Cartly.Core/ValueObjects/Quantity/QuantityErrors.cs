using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// The quantities <see cref="Quantity.Create"/> refuses: invalid input, 400. The request
/// validators usually refuse the same input first, with its field.
/// </summary>
public static class QuantityErrors
{
    public static readonly Error NotPositive = Result.Invalid(
        ErrorCodes.QuantityNotPositive,
        "A quantity must be more than zero."
    );

    public static Error TooPrecise(int maxDecimals) =>
        Result.Invalid(
            ErrorCodes.QuantityTooPrecise,
            $"A quantity can't have more than {maxDecimals} decimal places."
        );

    public static Error NotWhole(MeasurementUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return Result.Invalid(
            ErrorCodes.QuantityNotWhole,
            $"A quantity in {unit.Name} must be a whole number."
        );
    }
}
