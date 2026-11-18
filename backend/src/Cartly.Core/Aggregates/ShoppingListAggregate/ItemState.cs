namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// An item's state. <see cref="ToBuy"/> and <see cref="InCart"/> exist on active lists;
/// completing the trip turns them into <see cref="NotPurchased"/> and <see cref="Purchased"/>.
/// Stored by name.
/// </summary>
public enum ItemState
{
    ToBuy = 1,
    InCart = 2,
    Purchased = 3,
    NotPurchased = 4,
}

public static class ItemStateExtensions
{
    extension(ItemState state)
    {
        /// <summary>Ticked: in the cart, or bought.</summary>
        public bool IsChecked => state is ItemState.InCart or ItemState.Purchased;

        /// <summary>The state a check or uncheck sets, which depends on the list's status.</summary>
        public static ItemState For(bool isChecked, ListStatus status) =>
            status == ListStatus.Completed
                ? isChecked
                    ? ItemState.Purchased
                    : ItemState.NotPurchased
                : isChecked
                    ? ItemState.InCart
                    : ItemState.ToBuy;
    }
}
