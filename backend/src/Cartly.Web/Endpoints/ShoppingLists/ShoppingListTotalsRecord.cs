namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>
/// A list's totals: <c>total</c> adds up every priced item, <c>cartTotal</c> the checked ones, and
/// <c>pricedItemCount</c> of <c>itemCount</c> says how complete the total is.
/// </summary>
public sealed record ShoppingListTotalsRecord(
    decimal Total,
    decimal CartTotal,
    int ItemCount,
    int PricedItemCount
);
