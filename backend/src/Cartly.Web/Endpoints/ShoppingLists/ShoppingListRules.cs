using Ardalis.SmartEnum;
using Cartly.Core.Aggregates.ShoppingListAggregate;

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

    public static IRuleBuilderOptions<T, decimal?> Amount<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.GreaterThanOrEqualTo(0).LessThan(10_000_000_000m);

    public static IRuleBuilderOptions<T, decimal?> QuantityValue<T>(
        this IRuleBuilder<T, decimal?> rule
    ) => rule.GreaterThan(0).LessThan(1_000_000_000m);

    public static readonly int NameMaxLength = ShoppingListName.MaxLength;
}
