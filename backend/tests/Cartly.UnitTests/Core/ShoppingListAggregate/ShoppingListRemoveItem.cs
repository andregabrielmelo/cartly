using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListRemoveItem
{
    [Fact]
    public void RemovesTheItem()
    {
        var list = New();
        var item = Add(list);

        list.RemoveItem(item.Id);

        list.Items.ShouldBeEmpty();
    }

    [Fact]
    public void ChangesNothingWhenTheItemIsAlreadyGone()
    {
        var list = New();
        Add(list);

        list.RemoveItem(ShoppingListItemId.New());

        list.Items.ShouldHaveSingleItem();
    }
}
