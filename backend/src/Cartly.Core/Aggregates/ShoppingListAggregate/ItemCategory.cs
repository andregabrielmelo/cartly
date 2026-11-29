using Ardalis.SmartEnum;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// The supermarket section an item is in. The value is the order the sections are listed in,
/// roughly a store's walking order.
/// </summary>
public sealed class ItemCategory : SmartEnum<ItemCategory>
{
    public static readonly ItemCategory Produce = new(nameof(Produce), 1);
    public static readonly ItemCategory Bakery = new(nameof(Bakery), 2);
    public static readonly ItemCategory Meat = new(nameof(Meat), 3);
    public static readonly ItemCategory Dairy = new(nameof(Dairy), 4);
    public static readonly ItemCategory Frozen = new(nameof(Frozen), 5);
    public static readonly ItemCategory Pantry = new(nameof(Pantry), 6);
    public static readonly ItemCategory Beverages = new(nameof(Beverages), 7);
    public static readonly ItemCategory Household = new(nameof(Household), 8);
    public static readonly ItemCategory PersonalCare = new(nameof(PersonalCare), 9);
    public static readonly ItemCategory Other = new(nameof(Other), 10);

    private ItemCategory(string name, int value)
        : base(name, value) { }

    public int SortOrder => Value;
}
