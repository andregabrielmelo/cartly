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

    public static Price Price(decimal amount, PriceBasis basis = PriceBasis.PerUnit) =>
        new(Money.Create(amount, Currency.BRL).Value, basis);

    public static ShoppingListItem Add(
        ShoppingList list,
        string name = "Milk",
        decimal? price = null,
        PriceBasis? basis = null,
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
                price is not null ? Price(price.Value, basis ?? PriceBasis.PerUnit) : null,
                Owner,
                Now
            )
            .IsSuccess.ShouldBeTrue();
        return list.Items.Single(item => item.Id == itemId);
    }
}
