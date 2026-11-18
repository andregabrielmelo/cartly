using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

/// <summary>Lists and items for the domain tests.</summary>
public static class TestLists
{
    public static readonly UserId Owner = UserId.From(1);
    public static readonly UserId Other = UserId.From(2);
    public static readonly DateTimeOffset Now = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly Today = new(2026, 11, 17);

    public static ShoppingList Active(Currency? currency = null, decimal? budget = null) =>
        ShoppingList
            .Create(
                Owner,
                ShoppingListName.From("Groceries"),
                currency ?? Currency.BRL,
                StoreName.From("Market"),
                budget,
                Now
            )
            .Value;

    public static ShoppingListItem Add(
        ShoppingList list,
        string name = "Milk",
        decimal? price = null,
        PriceBasis? basis = null,
        decimal? quantity = null,
        MeasurementUnit? unit = null,
        ShoppingListItemId? id = null
    ) =>
        list.AddItem(
            id ?? ShoppingListItemId.New(),
            ItemName.From(name),
            ItemCategory.Dairy,
            null,
            quantity is { } q ? Quantity.Create(q, unit ?? MeasurementUnit.Piece).Value : null,
            price is { } p
                ? new ItemPrice(Money.Create(p, list.Currency).Value, basis ?? PriceBasis.PerUnit)
                : null,
            Owner,
            Now
        ).Value;

    public static ShoppingList Completed(
        out ShoppingListItem bought,
        out ShoppingListItem notBought
    )
    {
        var list = Active();
        bought = Add(list, "Bread", price: 8.50m);
        notBought = Add(list, "Eggs", price: 12m);
        list.SetItemChecked(bought.Id, true, Owner, Now);
        list.Complete(Today, carryOver: false, Owner, Now);
        return list;
    }
}
