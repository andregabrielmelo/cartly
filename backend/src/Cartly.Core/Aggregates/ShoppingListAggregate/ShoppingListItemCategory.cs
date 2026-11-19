namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// The supermarket section an item is in, listed in roughly a store's walking order: the
/// numbers are the order the sections are shown in. Stored by name.
/// </summary>
public enum ShoppingListItemCategory
{
    Produce = 1,
    Bakery = 2,
    Meat = 3,
    Dairy = 4,
    Frozen = 5,
    Pantry = 6,
    Beverages = 7,
    Household = 8,
    PersonalCare = 9,
    Other = 10,
}
