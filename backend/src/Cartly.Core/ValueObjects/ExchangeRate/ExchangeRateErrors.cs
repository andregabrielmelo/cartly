namespace Cartly.Core.ValueObjects;

/// <summary>The rates <see cref="ExchangeRate.Create"/> refuses: invalid input, 400.</summary>
public static class ExchangeRateErrors
{
    public static readonly Error SameCurrency = Result.Invalid(
        "An exchange rate must be between two different currencies."
    );

    public static readonly Error NotPositive = Result.Invalid(
        "An exchange rate must be more than zero."
    );
}
