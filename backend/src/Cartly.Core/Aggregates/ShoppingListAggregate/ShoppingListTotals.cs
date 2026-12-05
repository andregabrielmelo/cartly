using Cartly.Core.Enumerations;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// A list's running totals: its items' line totals, added up as <see cref="Money"/>.
/// </summary>
/// <param name="Total">Every priced item.</param>
/// <param name="CartTotal">The priced items already in the cart (checked).</param>
/// <param name="ItemCount">Every item on the list.</param>
/// <param name="PricedItemCount">Those with a price: "the total of 5 of 8 items".</param>
public sealed record ShoppingListTotals(
    Money Total,
    Money CartTotal,
    int ItemCount,
    int PricedItemCount
)
{
    public static ShoppingListTotals For(
        IReadOnlyCollection<ShoppingListItem> items,
        Currency currency
    )
    {
        ArgumentNullException.ThrowIfNull(items);
        var priced = items.Where(item => item.LineTotal is not null).ToList();
        return new ShoppingListTotals(
            Sum(priced, currency),
            Sum(priced.Where(item => item.IsChecked), currency),
            items.Count,
            priced.Count
        );
    }

    // Each line total is already exact to the currency, so the sum is too. Money.Add throws for
    // a line in another currency instead of adding it.
    private static Money Sum(IEnumerable<ShoppingListItem> priced, Currency currency) =>
        priced.Aggregate(Money.Zero(currency), (total, item) => total.Add(item.LineTotal!));
}
