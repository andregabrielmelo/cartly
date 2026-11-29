using Cartly.UseCases.ShoppingLists;

namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>A list on the lists page: its totals, without its items.</summary>
public sealed record ShoppingListSummaryRecord(
    Guid Id,
    string Name,
    string? Store,
    string Currency,
    DateTimeOffset UpdatedAtUtc,
    int ItemCount,
    int CheckedItemCount,
    int PricedItemCount,
    decimal Total,
    decimal CartTotal,
    string YourRole,
    string OwnerName
)
{
    public static ShoppingListSummaryRecord From(ShoppingListSummaryDto list) =>
        new(
            list.Id.Value,
            list.Name.Value,
            list.Store?.Value,
            list.Currency.Name,
            list.UpdatedAtUtc,
            list.ItemCount,
            list.CheckedItemCount,
            list.PricedItemCount,
            list.Total,
            list.CartTotal,
            list.YourRole.ToString(),
            list.OwnerName.Value
        );
}
