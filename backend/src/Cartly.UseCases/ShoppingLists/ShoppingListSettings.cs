using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>Shopping list defaults (<c>ShoppingLists</c> in settings).</summary>
public sealed class ShoppingListSettings
{
    public const string SectionName = "ShoppingLists";

    /// <summary>The currency of a new list that doesn't name one: an ISO 4217 code Cartly supports.</summary>
    public string DefaultCurrency { get; set; } = Currency.BRL.Name;

    public static bool IsValid(ShoppingListSettings settings) =>
        settings is not null && Currency.TryFromName(settings.DefaultCurrency, out _);
}
