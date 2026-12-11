namespace Cartly.Core.ValueObjects;

/// <summary>The error codes of <see cref="Quantity.Create"/>, which clients tie to a form field.</summary>
public static class QuantityErrors
{
    public const string NotPositive = "Quantity.NotPositive";
    public const string TooManyDecimals = "Quantity.TooManyDecimals";
    public const string NotWhole = "Quantity.NotWhole";

    /// <summary>A unit was given without a quantity (a use case's own rule).</summary>
    public const string UnitNeedsValue = "Quantity.UnitNeedsValue";
}
