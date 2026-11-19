namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// An item's state. <see cref="ToBuy"/> and <see cref="InCart"/> exist on active lists;
/// completing the trip turns them into <see cref="NotPurchased"/> and <see cref="Purchased"/>.
/// Stored by name.
/// </summary>
public enum ShoppingListItemState
{
    ToBuy = 1,
    InCart = 2,
    Purchased = 3,
    NotPurchased = 4,
}

public static class ItemStateExtensions
{
    extension(ShoppingListItemState state)
    {
        /// <summary>Ticked: in the cart, or bought.</summary>
        public bool IsChecked =>
            state is ShoppingListItemState.InCart or ShoppingListItemState.Purchased;

        /// <summary>The state a check or uncheck sets, which depends on the list's status.</summary>
        public static ShoppingListItemState For(bool isChecked, ShoppingListStatus status) =>
            status == ShoppingListStatus.Completed
                ? isChecked
                    ? ShoppingListItemState.Purchased
                    : ShoppingListItemState.NotPurchased
                : isChecked
                    ? ShoppingListItemState.InCart
                    : ShoppingListItemState.ToBuy;
    }
}
