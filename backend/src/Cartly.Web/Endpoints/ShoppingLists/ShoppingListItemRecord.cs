using Cartly.UseCases.ShoppingLists;

namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>An item; <c>isChecked</c> means it's in the cart.</summary>
public sealed record ShoppingListItemRecord(
    Guid Id,
    string Name,
    string? Note,
    decimal? Quantity,
    string? Unit,
    decimal? PriceAmount,
    string? PriceBasis,
    decimal? LineTotal,
    bool IsChecked,
    int AddedBy,
    DateTimeOffset AddedAtUtc,
    int? CheckedBy,
    DateTimeOffset? CheckedAtUtc
)
{
    public static ShoppingListItemRecord From(ShoppingListItemDto item) =>
        new(
            item.Id.Value,
            item.Name.Value,
            item.Note?.Value,
            item.Quantity,
            item.Unit?.Name,
            item.PriceAmount,
            item.PriceBasis?.ToString(),
            item.LineTotal,
            item.IsChecked,
            item.AddedBy.Value,
            item.AddedAtUtc,
            item.CheckedBy?.Value,
            item.CheckedAtUtc
        );
}
