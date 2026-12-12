using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// The amounts <see cref="Money.Create"/> refuses: invalid input, 400. The request validators
/// usually refuse the same input first, with its field.
/// </summary>
public static class MoneyErrors
{
    public static readonly Error Negative = Result.Invalid("An amount can't be negative.");

    public static Error TooPrecise(Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        return Result.Invalid(
            $"An amount in {currency.Code} can't have more than {currency.MinorUnits} decimal places."
        );
    }
}
