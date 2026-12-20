using Cartly.UseCases.ShoppingLists;

namespace Cartly.Web.Endpoints.ShoppingListItems;

/// <summary>
/// An item; <c>isChecked</c> means it's in the cart. <c>unitPrice</c> is the price of one unit of
/// <c>unit</c>, and <c>lineTotal</c> is it times the quantity, rounded to the currency.
/// </summary>
public sealed record ShoppingListItemRecord(
    Guid Id,
    string Name,
    string? Note,
    decimal? Quantity,
    string? Unit,
    decimal? UnitPrice,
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
            item.UnitPrice,
            item.LineTotal,
            item.IsChecked,
            item.AddedBy.Value,
            item.AddedAtUtc,
            item.CheckedBy?.Value,
            item.CheckedAtUtc
        );
}
