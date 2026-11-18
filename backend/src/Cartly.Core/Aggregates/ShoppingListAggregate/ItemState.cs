using Ardalis.SmartEnum;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// An item's state. <see cref="ToBuy"/> and <see cref="InCart"/> exist on active lists;
/// completing the trip turns them into <see cref="NotPurchased"/> and <see cref="Purchased"/>.
/// </summary>
public sealed class ItemState : SmartEnum<ItemState>
{
    public static readonly ItemState ToBuy = new(nameof(ToBuy), 1, isChecked: false);
    public static readonly ItemState InCart = new(nameof(InCart), 2, isChecked: true);
    public static readonly ItemState Purchased = new(nameof(Purchased), 3, isChecked: true);
    public static readonly ItemState NotPurchased = new(nameof(NotPurchased), 4, isChecked: false);

    private ItemState(string name, int value, bool isChecked)
        : base(name, value) => IsChecked = isChecked;

    /// <summary>Ticked: in the cart, or bought.</summary>
    public bool IsChecked { get; }

    /// <summary>The state a check or uncheck sets, which depends on the list's status.</summary>
    public static ItemState For(bool isChecked, ListStatus status) =>
        status == ListStatus.Completed
            ? isChecked
                ? Purchased
                : NotPurchased
            : isChecked
                ? InCart
                : ToBuy;
}
