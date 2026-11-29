using Ardalis.SmartEnum;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>Validation rules and parsing the shopping list requests share.</summary>
public static class ShoppingListRules
{
    /// <summary>The SmartEnum named <paramref name="name"/> (case-insensitive), or null when none is sent.</summary>
    public static TEnum? Parse<TEnum>(string? name)
        where TEnum : SmartEnum<TEnum> =>
        string.IsNullOrWhiteSpace(name) ? null : SmartEnum<TEnum>.FromName(name, ignoreCase: true);

    public static IRuleBuilderOptions<T, string?> OneOf<T, TEnum>(
        this IRuleBuilder<T, string?> rule
    )
        where TEnum : SmartEnum<TEnum> =>
        rule.Must(name =>
                string.IsNullOrWhiteSpace(name)
                || SmartEnum<TEnum>.TryFromName(name, ignoreCase: true, out _)
            )
            .WithMessage(
                $"Must be one of: {string.Join(", ", SmartEnum<TEnum>.List.Select(value => value.Name))}."
            );

    /// <summary>
    /// The enum value named <paramref name="name"/> (case-insensitive), or null when none is sent.
    /// Only names: a number such as "3" isn't a value the API accepts.
    /// </summary>
    public static TEnum? ParseEnum<TEnum>(string? name)
        where TEnum : struct, Enum =>
        string.IsNullOrWhiteSpace(name) ? null : FindEnum<TEnum>(name);

    public static IRuleBuilderOptions<T, string?> OneOfEnum<T, TEnum>(
        this IRuleBuilder<T, string?> rule
    )
        where TEnum : struct, Enum =>
        rule.Must(name => string.IsNullOrWhiteSpace(name) || FindEnum<TEnum>(name) is not null)
            .WithMessage($"Must be one of: {string.Join(", ", Enum.GetNames<TEnum>())}.");

    private static TEnum? FindEnum<TEnum>(string name)
        where TEnum : struct, Enum
    {
        foreach (var value in Enum.GetValues<TEnum>())
        {
            if (string.Equals(value.ToString(), name.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }
        return null;
    }

    public static IRuleBuilderOptions<T, string?> Text<T>(
        this IRuleBuilder<T, string?> rule,
        int maxLength
    ) =>
        rule.Must(text => text is null || !string.IsNullOrWhiteSpace(text))
            .WithMessage("Must not be blank.")
            .MaximumLength(maxLength);

    // The domain checks these too (Money and Quantity): checking here as well gives the common
    // case a 400 under the request's own field, before the use case runs.

    // The most decimals any supported currency has (ISO 4217 minor units). The list's own
    // currency may allow fewer; the domain checks that (Money.Create).
    private static readonly int MaxMinorUnits = Core.ValueObjects.Currency.List.Max(currency =>
        currency.MinorUnits
    );

    /// <summary>An amount of money: not negative, and no more decimals than a currency can have.</summary>
    public static IRuleBuilderOptions<T, decimal?> Amount<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.GreaterThanOrEqualTo(0)
            .LessThan(10_000_000_000m)
            .PrecisionScale(12, MaxMinorUnits, ignoreTrailingZeros: true)
            .WithMessage($"Must have at most {MaxMinorUnits} decimal places.");

    /// <summary>A quantity: more than zero, at most 3 decimals.</summary>
    public static IRuleBuilderOptions<T, decimal?> QuantityValue<T>(
        this IRuleBuilder<T, decimal?> rule
    ) =>
        rule.GreaterThan(0)
            .LessThan(1_000_000_000m)
            .PrecisionScale(12, Core.ValueObjects.Quantity.MaxDecimals, ignoreTrailingZeros: true)
            .WithMessage(
                $"Must have at most {Core.ValueObjects.Quantity.MaxDecimals} decimal places."
            );

    /// <summary>
    /// Whether <paramref name="quantity"/> fits <paramref name="unitName"/>: a whole number for
    /// units counted in pieces or packs. A unit that isn't sent counts as <paramref name="fallback"/>.
    /// </summary>
    public static bool FitsUnit(decimal? quantity, string? unitName, MeasurementUnit? fallback)
    {
        if (quantity is null)
        {
            return true;
        }
        var unit = SmartEnum<MeasurementUnit>.TryFromName(
            unitName ?? string.Empty,
            ignoreCase: true,
            out var named
        )
            ? named
            : fallback;
        return unit is null || unit.AllowsFraction || decimal.Truncate(quantity.Value) == quantity;
    }

    public static readonly int NameMaxLength = ShoppingListName.MaxLength;
}
