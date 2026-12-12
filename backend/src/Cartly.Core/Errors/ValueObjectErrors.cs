using Cartly.Core.Enumerations;

namespace Cartly.Core.Errors;

/// <summary>
/// The values from the outside world that Core's value objects refuse (<c>Money.Create</c>,
/// <c>Quantity.Create</c>, <c>ExchangeRate.Create</c>). Validation errors, 400; the request
/// validators usually catch the same input first, with its field.
/// </summary>
public static class ValueObjectErrors
{
    public static readonly Error NegativeAmount = Error.Validation(
        ErrorCodes.MoneyNegative,
        "An amount can't be negative."
    );

    public static readonly Error QuantityNotPositive = Error.Validation(
        ErrorCodes.QuantityNotPositive,
        "A quantity must be more than zero."
    );

    public static readonly Error ExchangeRateSameCurrency = Error.Validation(
        ErrorCodes.ExchangeRateSameCurrency,
        "An exchange rate must be between two different currencies."
    );

    public static readonly Error ExchangeRateNotPositive = Error.Validation(
        ErrorCodes.ExchangeRateNotPositive,
        "An exchange rate must be more than zero."
    );

    public static Error AmountTooPrecise(Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        return Error.Validation(
            ErrorCodes.MoneyTooPrecise,
            $"An amount in {currency.Code} can't have more than {currency.MinorUnits} decimal places."
        );
    }

    public static Error QuantityTooPrecise(int maxDecimals) =>
        Error.Validation(
            ErrorCodes.QuantityTooPrecise,
            $"A quantity can't have more than {maxDecimals} decimal places."
        );

    public static Error QuantityNotWhole(MeasurementUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return Error.Validation(
            ErrorCodes.QuantityNotWhole,
            $"A quantity in {unit.Name} must be a whole number."
        );
    }
}
