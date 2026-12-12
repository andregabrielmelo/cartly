using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListAddItem
{
    [Fact]
    public void AddsAnUncheckedItemAtTheEnd()
    {
        var list = New();
        var first = Add(list, "Milk");

        var second = Add(list, "Bread", price: 8.50m, quantity: 2m);

        second.IsChecked.ShouldBeFalse();
        second.Position.ShouldBeGreaterThan(first.Position);
        second.LineTotal!.Amount.ShouldBe(17m);
        second.AddedBy.ShouldBe(Owner);
    }

    [Fact]
    public void IsIdempotentOnTheItemsId()
    {
        var list = New();
        var id = ShoppingListItemId.New();
        Add(list, "Milk", id: id);

        Add(list, "Milk again", id: id);

        list.Items.ShouldHaveSingleItem().Name.Value.ShouldBe("Milk");
    }

    [Fact]
    public void RefusesMoreThanTheMaximum()
    {
        var list = New();
        for (var i = 0; i < ShoppingList.MaxItems; i++)
        {
            Add(list, $"Item {i}");
        }

        Should.Throw<TooManyItemsException>(() =>
            list.AddItem(
                ShoppingListItemId.New(),
                ShoppingListItemName.From("One too many"),
                null,
                null,
                null,
                Owner,
                Now
            )
        );
    }

    [Fact]
    public void ThrowsGivenAPriceInAnotherCurrency()
    {
        var list = New();
        var dollars = Money.Create(1m, Currency.USD).ShouldSucceed();

        Should.Throw<InvalidOperationException>(() =>
            list.AddItem(
                ShoppingListItemId.New(),
                ShoppingListItemName.From("Gum"),
                null,
                null,
                dollars,
                Owner,
                Now
            )
        );
    }
}
