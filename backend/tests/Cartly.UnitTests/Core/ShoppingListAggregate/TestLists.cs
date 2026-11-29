using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

/// <summary>Lists and items for the domain tests.</summary>
public static class TestLists
{
    public static readonly UserId Owner = UserId.From(1);
    public static readonly UserId Other = UserId.From(2);
    public static readonly DateTimeOffset Now = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    public static ShoppingList New() =>
        ShoppingList.Create(
            Owner,
            ShoppingListName.From("Groceries"),
            Currency.BRL,
            StoreName.From("Market")
        );

    public static Money UnitPrice(decimal amount) => Money.Create(amount, Currency.BRL).Value;

    public static ShoppingListItem Add(
        ShoppingList list,
        string name = "Milk",
        decimal? price = null,
        decimal? quantity = null,
        MeasurementUnit? unit = null,
        ShoppingListItemId? id = null
    )
    {
        var itemId = id ?? ShoppingListItemId.New();
        list.AddItem(
                itemId,
                ShoppingListItemName.From(name),
                null,
                quantity is not null
                    ? Quantity.Create(quantity.Value, unit ?? MeasurementUnit.Piece).Value
                    : null,
                price is not null ? UnitPrice(price.Value) : null,
                Owner,
                Now
            )
            .IsSuccess.ShouldBeTrue();
        return list.Items.Single(item => item.Id == itemId);
    }
}
