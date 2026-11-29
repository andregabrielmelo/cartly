namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// A list's running totals, from its items' line totals (each already rounded to the currency).
/// </summary>
/// <param name="PlannedTotal">Every item still meant to be bought: all but <see cref="ItemState.NotPurchased"/>.</param>
/// <param name="CartTotal">Items in the cart, or bought.</param>
/// <param name="ItemCount">The items counted in <paramref name="PlannedTotal"/>.</param>
/// <param name="PricedItemCount">Those of them with a price: "the total of 5 of 8 items".</param>
public sealed record ShoppingListTotals(
    Money PlannedTotal,
    Money CartTotal,
    int ItemCount,
    int PricedItemCount,
    BudgetStatus BudgetStatus
)
{
    public static ShoppingListTotals For(
        IEnumerable<ShoppingListItem> items,
        Currency currency,
        Money? budget
    )
    {
        var planned = 0m;
        var cart = 0m;
        var itemCount = 0;
        var pricedCount = 0;
        foreach (var item in items)
        {
            if (item.State == ItemState.NotPurchased)
            {
                continue;
            }
            itemCount++;
            if (item.LineTotal is not { } lineTotal)
            {
                continue;
            }
            pricedCount++;
            planned += lineTotal;
            if (item.State.IsChecked)
            {
                cart += lineTotal;
            }
        }
        var plannedTotal = Money.Rounded(planned, currency);
        return new ShoppingListTotals(
            plannedTotal,
            Money.Rounded(cart, currency),
            itemCount,
            pricedCount,
            BudgetStatus.For(budget, plannedTotal, pricedCount)
        );
    }
}
