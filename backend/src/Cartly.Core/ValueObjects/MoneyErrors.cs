namespace Cartly.Core.ValueObjects;

/// <summary>The error codes of <see cref="Money.Create"/>, which clients tie to a form field.</summary>
public static class MoneyErrors
{
    public const string Negative = "Money.Negative";
    public const string TooManyDecimals = "Money.TooManyDecimals";
}
